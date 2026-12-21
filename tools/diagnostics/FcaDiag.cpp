#include "../../src/Native/IPC/IpcServer.hpp"

#include <Windows.h>
#include <cstdlib>
#include <iostream>
#include <string>

namespace {

bool WriteAll(HANDLE hPipe, const uint8_t* data, size_t len) {
    size_t sent = 0;
    while (sent < len) {
        DWORD written = 0;
        if (!WriteFile(hPipe, data + sent, static_cast<DWORD>(len - sent), &written, nullptr) || written == 0) {
            return false;
        }
        sent += written;
    }
    return true;
}

bool ReadAll(HANDLE hPipe, uint8_t* data, size_t len) {
    size_t got = 0;
    while (got < len) {
        DWORD read = 0;
        if (!ReadFile(hPipe, data + got, static_cast<DWORD>(len - got), &read, nullptr) || read == 0) {
            return false;
        }
        got += read;
    }
    return true;
}

} // namespace

int wmain(int argc, wchar_t* argv[]) {
    if (argc < 3) {
        std::wcerr << L"Usage: FcaDiag <pid> <COMMAND> [payloadJson]\n";
        std::wcerr << L"Example: FcaDiag 12340 HELLO\n";
        std::wcerr << L"         FcaDiag 12340 SET_MULTIPLIER {\"multiplier\":2.0}\n";
        return 1;
    }

    const uint32_t pid = static_cast<uint32_t>(_wtoi(argv[1]));
    if (pid == 0) {
        std::wcerr << L"Invalid PID.\n";
        return 1;
    }

    std::string command;
    {
        int n = WideCharToMultiByte(CP_UTF8, 0, argv[2], -1, nullptr, 0, nullptr, nullptr);
        if (n > 1) {
            command.resize(static_cast<size_t>(n - 1));
            WideCharToMultiByte(CP_UTF8, 0, argv[2], -1, command.data(), n, nullptr, nullptr);
        }
    }

    std::string payload = "{}";
    if (argc >= 4) {
        int n = WideCharToMultiByte(CP_UTF8, 0, argv[3], -1, nullptr, 0, nullptr, nullptr);
        if (n > 1) {
            payload.resize(static_cast<size_t>(n - 1));
            WideCharToMultiByte(CP_UTF8, 0, argv[3], -1, payload.data(), n, nullptr, nullptr);
        }
    }

    const std::wstring pipeName = L"\\\\.\\pipe\\ForagerCraftingAccelerator." + std::to_wstring(pid);
    HANDLE hPipe = CreateFileW(pipeName.c_str(), GENERIC_READ | GENERIC_WRITE, 0, nullptr, OPEN_EXISTING, 0, nullptr);
    if (hPipe == INVALID_HANDLE_VALUE) {
        std::wcerr << L"Failed to connect to pipe: " << pipeName << L" (err=" << GetLastError() << L")\n";
        return 2;
    }

    const std::string request = "{\"requestId\":1,\"command\":\"" + command +
        "\",\"pid\":" + std::to_string(pid) +
        ",\"fingerprint\":\"\",\"payload\":" + payload + "}";

    uint8_t outHdr[fca::native::kIpcHeaderSize]{};
    fca::native::IpcServer::BuildHeader(outHdr, static_cast<uint32_t>(request.size()));

    if (!WriteAll(hPipe, outHdr, sizeof(outHdr)) ||
        !WriteAll(hPipe, reinterpret_cast<const uint8_t*>(request.data()), request.size())) {
        std::wcerr << L"Failed to send IPC request.\n";
        CloseHandle(hPipe);
        return 3;
    }

    uint8_t inHdr[fca::native::kIpcHeaderSize]{};
    uint32_t respLen = 0;
    if (!ReadAll(hPipe, inHdr, sizeof(inHdr)) ||
        !fca::native::IpcServer::ParseAndValidateHeader(inHdr, respLen)) {
        std::wcerr << L"Failed to read or validate IPC response header.\n";
        CloseHandle(hPipe);
        return 4;
    }

    std::string response(respLen, '\0');
    if (!ReadAll(hPipe, reinterpret_cast<uint8_t*>(response.data()), respLen)) {
        std::wcerr << L"Failed to read IPC response payload.\n";
        CloseHandle(hPipe);
        return 5;
    }

    CloseHandle(hPipe);
    std::cout << response << "\n";
    return 0;
}
