# Environment Inspection Report

> Status: In progress (Phase 0, Step 0.4).

## 1. Operating System & Storage

- **OS:** Microsoft Windows 11 Home Single Language (`10.0.26300`, 64-bit)
- **Drives:**
  - `C:\` — 173.9 GB free
  - `F:\` — 63.6 GB free

## 2. Windows SDK, Visual Studio Build Tools & MSVC Toolchains (Step 0.4)

| Component | Status | Path / Version |
|---|---|---|
| Visual Studio / Build Tools (`vswhere.exe`) | **NOT FOUND** | Checked `C:\Program Files (x86)\Microsoft Visual Studio\Installer\vswhere.exe` and uninstall registry keys |
| MSVC `cl.exe` (x86 / x64) | **NOT FOUND** | Not in `PATH` or default Visual Studio directories |
| `msbuild.exe` / `link.exe` / `nmake.exe` | **NOT FOUND** | Not in `PATH` |
| Windows SDK 10 (`Include` / `Lib`) | **NOT FOUND** | Checked `C:\Program Files (x86)\Windows Kits\10` and uninstall registry keys |
| `clang` / `clang++` / `lld` | **NOT FOUND** | Not in `PATH` |
| MinGW-w64 `gcc` / `g++` (WinLibs x86_64 UCRT) | **FOUND** (x64 only) | `16.2.0` (`BrechtSanders.WinLibs.POSIX.UCRT` via WinGet) |
| `ninja` | **FOUND** | `1.13.2` (bundled with WinLibs) |
| `winget` | **FOUND** | `C:\Users\1977h\AppData\Local\Microsoft\WindowsApps\winget.exe` |

### Notes for Step 0.4
- `AGENTS.md` prefers **MSVC + Windows SDK** with matching **x86/x64** toolchains for the native hook engine and injector.
- Currently **no MSVC toolchain and no Windows SDK** are installed, and WinLibs MinGW-w64 is `x86_64` only (cannot build x86 binaries if `Forager.exe` turns out to be 32-bit).
- Install **Visual Studio Build Tools** with the **"Desktop development with C++"** workload (MSVC x86/x64 + Windows 10/11 SDK) via `winget` or the Visual Studio Installer before Phase 8 native builds.
