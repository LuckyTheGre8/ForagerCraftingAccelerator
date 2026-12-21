# Testing & Validation Report

> Status: Outline placeholder (populated in Phases 9, 10, 15, and 16).
> Rule: Clearly separate **Unit**, **Simulated/Integration**, and **LiveGame** test results. Never claim an unrun game test passed.

## 1. Test Environment & Test Save Copy Setup

## 2. Automated Unit Tests (`Core.Tests` / `Native.Tests`)

## 3. Simulated / Integration Tests (`Integration.Tests`)

## 4. Prototype Build & Live Game Benchmarks (Step 9.6)

### 4.1 Native x86 Build Verification — **PASS**
- Built with `MSVC 19.44.35230.0` (`-G "Visual Studio 17 2022" -A Win32`), Windows SDK `10.0.26100.0`, MinHook `v1.3.3` (`hde32.c`):
  - `build/native-x86/lib/x86/Release/minhook.lib`
  - `build/native-x86/lib/x86/Release/fca_native_core.lib`
  - `build/native-x86/bin/x86/Release/ForagerHook.x86.dll`
  - `build/native-x86/bin/x86/Release/FcaDiag.x86.exe`
- **0 compiler warnings, 0 errors** (only CMake deprecation notice for `FetchContent_Populate`).

### 4.2 Live In-Game 2× / 5× Prototype Test — **NOT RUN / BLOCKED**
- **Reason (honest):** No hooks in `profiles/forager/forager-v4.1.9-x86.json` are marked `verified: true` yet. Per `AGENTS.md` and `INSTRUCTIONS.md`, `PrototypeHookInstaller` refuses to hook unverified functions until Phase 4 dynamic verification (Ghidra + x32dbg/Cheat Engine write-trace on a **test save copy**) proves the exact timer update routine and completion semantics.
- **No fabricated game timings are recorded.**

### 4.3 Full Scaling Benchmarks (1× to 100× & Instant)
*(Pending Phase 16 live testing.)*

## 5. Non-Interference Verification Checklist
- Player movement
- Attack speed & combat
- Mining
- Enemy AI & NPC behaviour
- Animations & UI animations
- Day/night cycles & weather
- General physics & global game time

## 6. Integrity & Recovery Verification
- Exact-once resource consumption & output generation
- Queues & simultaneous multi-station operation
- Save reload continuity
- Detach / Restore / Restart recovery

## 7. Native Hook Overhead & Global-Timer Audit (Step 10.9)

- **Static Global Timing API Audit (`src/Native/`):** **PASS**
  - Checked for `QueryPerformanceCounter`, `QueryPerformanceFrequency`, `GetTickCount*`, `timeGetTime`, `GetSystemTimeAsFileTime`, `NtQuerySystemTime`, and `SetTimer`.
  - **Zero** global timing API hooks exist. The only API reference is a read-only `GetTickCount64()` call inside `NativeLogger.cpp` (timestamping log entries off hook hot paths).
- **Runtime Hook Overhead Measurements:** Pending Phase 16 live game execution (no hooks currently enabled on unverified targets).
