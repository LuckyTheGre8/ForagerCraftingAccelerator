#include <Windows.h>
#include <TlHelp32.h>
#include <algorithm>
#include <cstdlib>
#include <cwctype>
#include <iostream>
#include <string>

namespace {

std::wstring ToLower(std::wstring s) {
    std::transform(s.begin(), s.end(), s.begin(), [](wchar_t ch) {
        return static_cast<wchar_t>(std::towlower(ch));
    });
    return s;
}

std::wstring BaseName(const std::wstring& path) {
    const size_t pos = path.find_last_of(L"\\/");
    return (pos == std::wstring::npos) ? path : path.substr(pos + 1);
}

bool MatchesCurrentArchitecture(HANDLE hProcess) {
#if defined(_M_IX86)
    constexpr USHORT kExpected = IMAGE_FILE_MACHINE_I386;
#elif defined(_M_X64)
    constexpr USHORT kExpected = IMAGE_FILE_MACHINE_AMD64;
#else
    return false;
#endif

    USHORT processMachine = IMAGE_FILE_MACHINE_UNKNOWN;
    USHORT nativeMachine = IMAGE_FILE_MACHINE_UNKNOWN;
    using FnIsWow64Process2 = BOOL(WINAPI*)(HANDLE, PUSHORT, PUSHORT);
    if (auto fn = reinterpret_cast<FnIsWow64Process2>(
            GetProcAddress(GetModuleHandleW(L"kernel32.dll"), "IsWow64Process2"))) {
        if (fn(hProcess, &processMachine, &nativeMachine)) {
            const USHORT effective = (processMachine == IMAGE_FILE_MACHINE_UNKNOWN)
                ? nativeMachine
                : processMachine;
            return effective == kExpected;
        }
    }

    BOOL isWow64 = FALSE;
    if (IsWow64Process(hProcess, &isWow64)) {
#if defined(_M_IX86)
        return isWow64 == TRUE;
#else
        return isWow64 == FALSE;
#endif
    }
    return false;
}

bool IsModuleLoaded(DWORD pid, const std::wstring& dllFileNameLower) {
    HANDLE snap = CreateToolhelp32Snapshot(TH32CS_SNAPMODULE | TH32CS_SNAPMODULE32, pid);
    if (snap == INVALID_HANDLE_VALUE) {
        return false;
    }

    MODULEENTRY32W me{};
    me.dwSize = sizeof(me);
    bool found = false;
    if (Module32FirstW(snap, &me)) {
        do {
            if (ToLower(me.szModule) == dllFileNameLower) {
                found = true;
                break;
            }
        } while (Module32NextW(snap, &me));
    }

    CloseHandle(snap);
    return found;
}

} // namespace

int wmain(int argc, wchar_t* argv[]) {
    DWORD pid = 0;
    std::wstring dllPath;

    for (int i = 1; i + 1 < argc; ++i) {
        const std::wstring arg = argv[i];
        if (arg == L"--pid") {
            pid = static_cast<DWORD>(_wtoi(argv[++i]));
        } else if (arg == L"--dll") {
            dllPath = argv[++i];
        }
    }

    if (pid == 0 || dllPath.empty()) {
        std::wcerr << L"Usage: Injector --pid <forager_pid> --dll <full_dll_path>\n";
        return 1;
    }

    wchar_t fullDllPath[MAX_PATH]{};
    DWORD fullLen = GetFullPathNameW(dllPath.c_str(), MAX_PATH, fullDllPath, nullptr);
    if (fullLen == 0 || fullLen >= MAX_PATH || GetFileAttributesW(fullDllPath) == INVALID_FILE_ATTRIBUTES) {
        std::wcerr << L"Error: DLL path does not exist or exceeds MAX_PATH.\n";
        return 2;
    }

    HANDLE hProcess = OpenProcess(
        PROCESS_CREATE_THREAD | PROCESS_QUERY_INFORMATION |
        PROCESS_VM_OPERATION | PROCESS_VM_WRITE | PROCESS_VM_READ,
        FALSE,
        pid);
    if (!hProcess) {
        std::wcerr << L"Error: OpenProcess failed (err=" << GetLastError() << L").\n";
        return 3;
    }

    // Refuse non-Forager targets strictly.
    wchar_t exePath[MAX_PATH]{};
    DWORD exeLen = MAX_PATH;
    if (!QueryFullProcessImageNameW(hProcess, 0, exePath, &exeLen) ||
        ToLower(BaseName(exePath)) != L"forager.exe") {
        std::wcerr << L"Error: Target PID is not Forager.exe. Refusing to inject.\n";
        CloseHandle(hProcess);
        return 4;
    }

    // Verify matching bitness before allocating/calling LoadLibraryW.
    if (!MatchesCurrentArchitecture(hProcess)) {
        std::wcerr << L"Error: Architecture mismatch between injector and target Forager.exe.\n";
        CloseHandle(hProcess);
        return 5;
    }

    const std::wstring targetDllNameLower = ToLower(BaseName(fullDllPath));
    if (IsModuleLoaded(pid, targetDllNameLower)) {
        std::wcout << L"OK: Module already loaded.\n";
        CloseHandle(hProcess);
        return 0;
    }

    const SIZE_T byteLen = (wcslen(fullDllPath) + 1) * sizeof(wchar_t);
    void* remoteBuf = VirtualAllocEx(hProcess, nullptr, byteLen, MEM_COMMIT | MEM_RESERVE, PAGE_READWRITE);
    if (!remoteBuf) {
        std::wcerr << L"Error: VirtualAllocEx failed (err=" << GetLastError() << ").\n";
        CloseHandle(hProcess);
        return 6;
    }

    SIZE_T written = 0;
    if (!WriteProcessMemory(hProcess, remoteBuf, fullDllPath, byteLen, &written) || written != byteLen) {
        std::wcerr << L"Error: WriteProcessMemory failed.\n";
        VirtualFreeEx(hProcess, remoteBuf, 0, MEM_RELEASE);
        CloseHandle(hProcess);
        return 7;
    }

    HMODULE hKernel32 = GetModuleHandleW(L"kernel32.dll");
    auto loadLibraryW = reinterpret_cast<LPTHREAD_START_ROUTINE>(GetProcAddress(hKernel32, "LoadLibraryW"));
    if (!loadLibraryW) {
        std::wcerr << L"Error: Failed to resolve LoadLibraryW.\n";
        VirtualFreeEx(hProcess, remoteBuf, 0, MEM_RELEASE);
        CloseHandle(hProcess);
        return 8;
    }

    HANDLE hThread = CreateRemoteThread(hProcess, nullptr, 0, loadLibraryW, remoteBuf, 0, nullptr);
    if (!hThread) {
        std::wcerr << L"Error: CreateRemoteThread failed (err=" << GetLastError() << ").\n";
        VirtualFreeEx(hProcess, remoteBuf, 0, MEM_RELEASE);
        CloseHandle(hProcess);
        return 9;
    }

    DWORD waitRes = WaitForSingleObject(hThread, 10000);
    CloseHandle(hThread);

    if (waitRes != WAIT_OBJECT_0) {
        // Do NOT free remoteBuf on timeout while remote thread may still read it.
        std::wcerr << L"Error: Remote LoadLibraryW thread timed out.\n";
        CloseHandle(hProcess);
        return 10;
    }

    VirtualFreeEx(hProcess, remoteBuf, 0, MEM_RELEASE);

    // Verify via module snapshot rather than DWORD GetExitCodeThread (safe for x86 and x64).
    if (!IsModuleLoaded(pid, targetDllNameLower)) {
        std::wcerr << L"Error: Module did not appear in target process module list.\n";
        CloseHandle(hProcess);
        return 11;
    }

    std::wcout << L"OK: Loaded " << targetDllNameLower << L" into PID " << pid << L".\n";
    CloseHandle(hProcess);
    return 0;
}
