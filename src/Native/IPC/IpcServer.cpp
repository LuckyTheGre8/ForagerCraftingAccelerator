#include "IpcServer.hpp"
#include "../RuntimeAnalysis/NativeLogger.hpp"

#include <Windows.h>
#include <sddl.h>
#include <cstring>
#include <vector>

#pragma comment(lib, "advapi32.lib")

namespace fca::native {

namespace {

uint16_t ReadU16LE(const uint8_t* p) {
    return static_cast<uint16_t>(p[0]) | (static_cast<uint16_t>(p[1]) << 8);
}

uint32_t ReadU32LE(const uint8_t* p) {
    return static_cast<uint32_t>(p[0])
        | (static_cast<uint32_t>(p[1]) << 8)
        | (static_cast<uint32_t>(p[2]) << 16)
        | (static_cast<uint32_t>(p[3]) << 24);
}

void WriteU16LE(uint8_t* p, uint16_t v) {
    p[0] = static_cast<uint8_t>(v & 0xFF);
    p[1] = static_cast<uint8_t>((v >> 8) & 0xFF);
}

void WriteU32LE(uint8_t* p, uint32_t v) {
    p[0] = static_cast<uint8_t>(v & 0xFF);
    p[1] = static_cast<uint8_t>((v >> 8) & 0xFF);
    p[2] = static_cast<uint8_t>((v >> 16) & 0xFF);
    p[3] = static_cast<uint8_t>((v >> 24) & 0xFF);
}

std::wstring BuildCurrentUserPipeSddl() {
    HANDLE hToken = nullptr;
    if (!OpenProcessToken(GetCurrentProcess(), TOKEN_QUERY, &hToken)) {
        return L"";
    }

    DWORD len = 0;
    GetTokenInformation(hToken, TokenUser, nullptr, 0, &len);
    std::vector<uint8_t> buf(len);
    std::wstring sddl;

    if (len > 0 && GetTokenInformation(hToken, TokenUser, buf.data(), len, &len)) {
        const auto* tokenUser = reinterpret_cast<const TOKEN_USER*>(buf.data());
        LPWSTR sidStr = nullptr;
        if (ConvertSidToStringSidW(tokenUser->User.Sid, &sidStr)) {
            sddl = L"D:(A;;GA;;;";
            sddl += sidStr;
            sddl += L")";
            LocalFree(sidStr);
        }
    }

    CloseHandle(hToken);
    return sddl;
}

bool ReadExact(HANDLE hPipe, uint8_t* buffer, size_t count, HANDLE stopEvent) {
    size_t offset = 0;
    while (offset < count) {
        OVERLAPPED ov{};
        ov.hEvent = CreateEventW(nullptr, TRUE, FALSE, nullptr);
        if (!ov.hEvent) return false;

        DWORD bytesRead = 0;
        BOOL ok = ReadFile(hPipe, buffer + offset, static_cast<DWORD>(count - offset), &bytesRead, &ov);
        if (!ok) {
            DWORD err = GetLastError();
            if (err == ERROR_IO_PENDING) {
                HANDLE waits[2] = { ov.hEvent, stopEvent };
                DWORD waitRes = WaitForMultipleObjects(stopEvent ? 2 : 1, waits, FALSE, INFINITE);
                if (waitRes != WAIT_OBJECT_0) {
                    CancelIo(hPipe);
                    CloseHandle(ov.hEvent);
                    return false;
                }
                if (!GetOverlappedResult(hPipe, &ov, &bytesRead, FALSE)) {
                    CloseHandle(ov.hEvent);
                    return false;
                }
            } else {
                CloseHandle(ov.hEvent);
                return false;
            }
        }

        CloseHandle(ov.hEvent);
        if (bytesRead == 0) return false;
        offset += bytesRead;
    }
    return true;
}

bool WriteExact(HANDLE hPipe, const uint8_t* buffer, size_t count) {
    size_t offset = 0;
    while (offset < count) {
        OVERLAPPED ov{};
        ov.hEvent = CreateEventW(nullptr, TRUE, FALSE, nullptr);
        if (!ov.hEvent) return false;

        DWORD bytesWritten = 0;
        BOOL ok = WriteFile(hPipe, buffer + offset, static_cast<DWORD>(count - offset), &bytesWritten, &ov);
        if (!ok) {
            if (GetLastError() == ERROR_IO_PENDING) {
                if (!GetOverlappedResult(hPipe, &ov, &bytesWritten, TRUE)) {
                    CloseHandle(ov.hEvent);
                    return false;
                }
            } else {
                CloseHandle(ov.hEvent);
                return false;
            }
        }

        CloseHandle(ov.hEvent);
        if (bytesWritten == 0) return false;
        offset += bytesWritten;
    }
    return true;
}

} // namespace

IpcServer::~IpcServer() {
    SignalStop();
    if (stopEvent_) {
        CloseHandle(static_cast<HANDLE>(stopEvent_));
        stopEvent_ = nullptr;
    }
}

bool IpcServer::ParseAndValidateHeader(const uint8_t header[kIpcHeaderSize], uint32_t& outPayloadLen) {
    const uint32_t magic = ReadU32LE(header);
    const uint16_t version = ReadU16LE(header + 4);
    const uint32_t payloadLen = ReadU32LE(header + 8);

    if (magic != kIpcMagic || version != kIpcProtocolVersion) {
        return false;
    }
    if (payloadLen == 0 || payloadLen > kIpcMaxPayloadBytes) {
        return false;
    }

    outPayloadLen = payloadLen;
    return true;
}

void IpcServer::BuildHeader(uint8_t header[kIpcHeaderSize], uint32_t payloadLen, uint16_t flags) {
    WriteU32LE(header, kIpcMagic);
    WriteU16LE(header + 4, kIpcProtocolVersion);
    WriteU16LE(header + 6, flags);
    WriteU32LE(header + 8, payloadLen);
}

void IpcServer::SignalStop() {
    if (stopEvent_) {
        SetEvent(static_cast<HANDLE>(stopEvent_));
    }
}

void IpcServer::Run(uint32_t processId, IpcRequestHandler handler, std::atomic<bool>& stopFlag) {
    if (!stopEvent_) {
        stopEvent_ = CreateEventW(nullptr, TRUE, FALSE, nullptr);
    }
    HANDLE hStop = static_cast<HANDLE>(stopEvent_);
    ResetEvent(hStop);

    const std::wstring pipeName = L"\\\\.\\pipe\\ForagerCraftingAccelerator." + std::to_wstring(processId);
    const std::wstring sddl = BuildCurrentUserPipeSddl();

    SECURITY_ATTRIBUTES sa{};
    sa.nLength = sizeof(sa);
    sa.bInheritHandle = FALSE;
    PSECURITY_DESCRIPTOR pSd = nullptr;
    if (!sddl.empty()) {
        ConvertStringSecurityDescriptorToSecurityDescriptorW(sddl.c_str(), SDDL_REVISION_1, &pSd, nullptr);
        sa.lpSecurityDescriptor = pSd;
    }

    HANDLE hPipe = CreateNamedPipeW(
        pipeName.c_str(),
        PIPE_ACCESS_DUPLEX | FILE_FLAG_OVERLAPPED,
        PIPE_TYPE_BYTE | PIPE_READMODE_BYTE | PIPE_WAIT | PIPE_REJECT_REMOTE_CLIENTS,
        1,
        kIpcMaxPayloadBytes + static_cast<DWORD>(kIpcHeaderSize),
        kIpcMaxPayloadBytes + static_cast<DWORD>(kIpcHeaderSize),
        0,
        pSd ? &sa : nullptr);

    if (pSd) {
        LocalFree(pSd);
    }

    if (hPipe == INVALID_HANDLE_VALUE) {
        NativeLogger::Instance().Error("IpcServer", "CreateNamedPipeW failed.");
        return;
    }

    while (!stopFlag.load(std::memory_order_acquire)) {
        OVERLAPPED ov{};
        ov.hEvent = CreateEventW(nullptr, TRUE, FALSE, nullptr);
        if (!ov.hEvent) break;

        BOOL connected = ConnectNamedPipe(hPipe, &ov);
        if (!connected) {
            DWORD err = GetLastError();
            if (err == ERROR_IO_PENDING) {
                HANDLE waits[2] = { ov.hEvent, hStop };
                DWORD waitRes = WaitForMultipleObjects(2, waits, FALSE, INFINITE);
                if (waitRes != WAIT_OBJECT_0) {
                    CancelIo(hPipe);
                    CloseHandle(ov.hEvent);
                    break;
                }
            } else if (err != ERROR_PIPE_CONNECTED) {
                CloseHandle(ov.hEvent);
                Sleep(50);
                continue;
            }
        }
        CloseHandle(ov.hEvent);

        while (!stopFlag.load(std::memory_order_acquire)) {
            uint8_t header[kIpcHeaderSize]{};
            if (!ReadExact(hPipe, header, kIpcHeaderSize, hStop)) {
                break;
            }

            uint32_t payloadLen = 0;
            if (!ParseAndValidateHeader(header, payloadLen)) {
                NativeLogger::Instance().Warning("IpcServer", "Rejected malformed FCA1 frame header.");
                break;
            }

            std::string reqJson(payloadLen, '\0');
            if (!ReadExact(hPipe, reinterpret_cast<uint8_t*>(reqJson.data()), payloadLen, hStop)) {
                break;
            }

            bool shutdownReq = false;
            std::string respJson;
            try {
                respJson = handler(reqJson, shutdownReq);
            } catch (...) {
                respJson = R"({"requestId":0,"command":"ERROR","pid":0,"fingerprint":"","success":false,"errorCode":"INTERNAL_ERROR","errorMessage":"Unhandled exception in IPC handler.","payload":{}})";
            }

            if (respJson.size() > kIpcMaxPayloadBytes) {
                respJson = R"({"requestId":0,"command":"ERROR","pid":0,"fingerprint":"","success":false,"errorCode":"RESPONSE_TOO_LARGE","errorMessage":"Response exceeded frame limit.","payload":{}})";
            }

            uint8_t outHeader[kIpcHeaderSize]{};
            BuildHeader(outHeader, static_cast<uint32_t>(respJson.size()));
            if (!WriteExact(hPipe, outHeader, kIpcHeaderSize) ||
                !WriteExact(hPipe, reinterpret_cast<const uint8_t*>(respJson.data()), respJson.size())) {
                break;
            }

            FlushFileBuffers(hPipe);
            if (shutdownReq) {
                stopFlag.store(true, std::memory_order_release);
                break;
            }
        }

        DisconnectNamedPipe(hPipe);
    }

    CloseHandle(hPipe);
}

} // namespace fca::native
