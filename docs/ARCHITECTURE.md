# Architecture

> Status: Outline placeholder (populated in Phases 2, 12, and 17).

## 1. High-Level System Overview

## 2. Backend Selection Matrix (Step 2.6)

| Backend | How It Works | Pros | Cons | Decision |
|---|---|---|---|---|
| **Native YYC Runtime Backend** | Targeted `Injector.x86.exe` loads `ForagerHook.x86.dll`, validates JSON profile (exe/`.text` SHA-256 + unique masked signatures), installs MinHook detours controlled over `FCA1` Named Pipe IPC | Standalone attach/detach; zero game-file edits; live atomic multiplier updates; per-system precision; reversible on detach | Requires verified per-build RE profile and MSVC x86 toolchain | **PRIMARY backend** for verified YYC builds |
| **Guided Memory-Discovery Backend** | Out-of-process read-only memory scanner (`VirtualQueryEx` + `ReadProcessMemory`) with guided workflow to isolate & verify candidate timers | Works on unknown/updated builds with zero patching risk; feeds new RE profiles | Not automatic across game restarts; read-only by default | **SECONDARY / diagnostic backend** (always available) |
| **Official Mod API Backend** | GML script loaded via Forager's in-game `mods/` menu (`[Forager_Scripting]`) | Lightweight if a user wants pure in-game scripting | Requires writing/enabling mod files inside game dir; not standalone attach/detach; no IPC control out of the box | **Optional reference only** (not primary) |

### Automatic Selection Rules
1. Detect `Forager.exe` PID, architecture (`IsWow64Process2`), and compute disk SHA-256 (`exe` + `.text` + optional `data.win`).
2. Match strictly against `profiles/forager/*.json`:
   - **Exact verified match (arch + exe hash + `.text` hash + unique signatures)** → select **Native YYC Runtime Backend** (`Compatible`).
   - **No matching profile (unknown/updated build)** → refuse native hooking/patching, set status to `UnsupportedBuild`, and expose **Guided Memory-Discovery Backend** (read-only) + Compatibility Report export.
3. Never fall back to global timing API hooks (`QueryPerformanceCounter`, `GetTickCount*`, `timeGetTime`).

## 3. Managed vs Native Separation
- `src/Desktop/` (WPF / .NET 10 LTS / MVVM)
- `src/Core/` (Detection, Fingerprinting, Profiles, IPC, Config, Logging)
- `src/Native/` (Injector, GameHook, MinHook, RuntimeAnalysis, SignatureScanner, TimerHooks, GameMakerRuntime)

## 4. IPC Protocol & Threading Model (`FCA1` Named Pipes)

## 5. DLL Loading & Injection Strategy (Step 12.1)

- **Selected Primary Mechanism:** **Launcher-controlled matching-architecture native injector** (`Injector.x86.exe` → `ForagerHook.x86.dll` for our confirmed 32-bit x86 `Forager.exe`).
- **Why not cross-bitness injection from x64 WPF?** Passing an x64 `LoadLibraryW` address to a 32-bit x86 target process crashes the game immediately. Dispatching to `Injector.x86.exe` ensures `kernel32!LoadLibraryW` is resolved inside matching x86 address space.
- **Why not `version.dll` proxy as default?** Dropping files into the game directory modifies the installation and risks conflicting with existing third-party proxies (e.g., `forager-coop`). A proxy remains strictly an opt-in fallback guarded by conflict detection.
- **Verification Gate:** `CreateRemoteThread` return value is never trusted alone (especially since `DWORD` exit codes truncate 64-bit `HMODULE`). Attachment requires:
  1. Target module snapshot confirmation (`CreateToolhelp32Snapshot`), AND
  2. Successful `FCA1` Named Pipe `HELLO` handshake matching `targetPid`, `protocolVersion == 1`, and `exeSha256`.

## 6. Safety Boundaries & Unload Lifecycle
