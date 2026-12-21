# Environment Inspection Report

> Status: Complete (Phase 0, Steps 0.4–0.7).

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

## 3. CMake & .NET 10 LTS SDK (Step 0.5)

| Component | Status | Path / Version |
|---|---|---|
| CMake | **FOUND** | `4.4.4` (`BrechtSanders.WinLibs.POSIX.UCRT` via WinGet) |
| `dotnet` host | **FOUND** | `10.0.11` (`C:\Program Files\dotnet\dotnet.exe`, `win-x64`) |
| .NET 10 SDK (`dotnet --list-sdks`) | **NOT FOUND** | No SDKs installed (cannot build `.sln`/`.csproj` or run `dotnet workload list`) |
| `Microsoft.NETCore.App` runtime | **FOUND** | `6.0.25`, `6.0.28`, `8.0.12`, `10.0.11` |
| `Microsoft.WindowsDesktop.App` runtime | **FOUND** | `6.0.25`, `6.0.28`, `8.0.12`, `10.0.11` (WPF runtime present; SDK missing) |

### Notes for Step 0.5
- On Windows, the **.NET 10 SDK** includes the Windows Desktop/WPF targeting pack (`net10.0-windows`) needed to build `src/Desktop/` (no separate workload install is required once the SDK is installed).
- Install the **.NET 10 SDK** (e.g., `winget install Microsoft.DotNet.SDK.10`) before Phase 5 `.NET` scaffolding and builds.

## 4. Reverse-Engineering & Analysis Tools (Step 0.6)

| Component | Status | Path / Version |
|---|---|---|
| Ghidra | **NOT FOUND** | Not in `PATH`, registry, or common install directories |
| Java / OpenJDK (required for Ghidra) | **NOT FOUND** | Not in `PATH` or uninstall registry |
| x64dbg / x32dbg | **NOT FOUND** | Not in `PATH`, registry, or common install directories |
| WinDbg / `cdb` | **NOT FOUND** | Not in `PATH` or uninstall registry |
| `dumpbin` (MSVC PE tool) | **NOT FOUND** | Not installed (comes with MSVC Build Tools) |
| GNU `objdump` / `readelf` (Binutils) | **FOUND** | `2.47.20260726` (WinLibs mingw64 via WinGet) |
| Cheat Engine | **FOUND** | `7.6` (`C:\Program Files\Cheat Engine\`) |
| UndertaleModTool | **NOT FOUND** | Not found in registry or common install directories |
| Radare2 (`r2`) | **NOT FOUND** | Not in `PATH` |
| Python | **NOT FOUND** | `python.exe` is only the Microsoft Store app execution alias |

### Notes for Step 0.6
- PE header inspection and hashing in Phase 1 can be performed read-only using built-in PowerShell/.NET APIs and GNU `objdump`.
- For Phase 3/4 deep YYC static analysis and dynamic debugging, **Ghidra** (plus OpenJDK 21+) and **x64dbg/x32dbg** (or WinDbg) are strongly recommended.
- `Cheat Engine 7.6` is already installed and can serve as an optional dynamic comparison reference during research (never as a runtime dependency or source of unverified offsets).

## 5. Local Forager Installation (Step 0.7)

- **Executable located:** **YES**
- **Path:** `F:\lucky\Forager-Steamrip.com\Forager v4.1.9\Forager.exe`
- **Currently running at inspection time:** **YES** (`Forager`, PID `3232`)
- **Steam library check:** Not installed under `f:\steam\steamapps\common\Forager`.
- **Important:** Do **not** assume this binary matches community `4.1.9` offsets or hashes. Full read-only fingerprinting (`PE` headers, architecture, `.text` SHA-256, `data.win`, GameMaker runtime, bundled DLLs) is deferred to **Phase 1**.

## 6. Readiness Checklist & Blockers Summary

| Item | Status | Required Before |
|---|---|---|
| Git repository & `.gitignore`/`.gitattributes` | Ready | Done (`0.1`) |
| Local `Forager.exe` available | Ready | Phase 1 |
| CMake (`4.4.4`) & Ninja (`1.13.2`) | Ready | Phase 5 / 8 |
| GNU Binutils (`objdump`, `readelf`) | Ready | Phase 1 (basic PE inspection) |
| Cheat Engine (`7.6`) | Ready (optional dynamic reference) | Phase 4 |
| **.NET 10 SDK (`10.0.405`)** | **Ready** (installed via `winget`) | Phase 5 (`dotnet build` / WPF / tests) |
| **Visual Studio Build Tools 2022 (`17.14.38010.16`) — MSVC `14.44.35207` (x86 & x64) + Windows SDK `10.0.26100.0`** | **Ready** (installed via `winget`) | Phase 8 (native C++20 hook & injector builds) |
| **Ghidra (+ OpenJDK 21+)** & **x64dbg/x32dbg** | **NOT INSTALLED** (recommended for Phase 3–4 deep ABI verification) | Phase 3–4 static decompilation & watchpoints |

### Toolchain Verification Results (Post-Install)
- **`.NET 10` (`10.0.405`):** `Core`, `Core.Tests`, and `Integration.Tests` restored and built cleanly (`0` warnings, `0` errors). `Desktop` reports `CS5001` (no `App.xaml` / `Main` yet — expected for empty Phase 5 skeleton before Phase 13).
- **`CMake` x86 (`-G "Visual Studio 17 2022" -A Win32`):** Configured and built cleanly with exit code `0`, detecting `MSVC 19.44.35230.0` (`Hostx64\x86\cl.exe`), Windows SDK `10.0.26100.0`, and fetching pinned MinHook `v1.3.3`.
