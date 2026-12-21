# Testing & Validation Report

> Status: Outline placeholder (populated in Phases 9, 10, 15, and 16).
> Rule: Clearly separate **Unit**, **Simulated/Integration**, and **LiveGame** test results. Never claim an unrun game test passed.

## 1. Test Environment & Test Save Copy Setup

## 2. Automated Unit Tests (`Core.Tests` / `Native.Tests`) — **PASS**
- **`Core.Tests` (`.NET 10.0.405` Release):** **37 / 37 passed** (`0` warnings, `0` errors)
  - Multiplier bounds & Models A–E (`CraftingTimeScalerTests`)
  - `FCA1` IPC framing, truncation, bad magic/version/size, malformed JSON (`IpcFrameCodecTests`)
  - Version profile schema & strict hash/arch rejection (`VersionProfileTests`)
  - Verified backup, corrupt-backup refusal & atomic restore (`FileBackupServiceTests`)
  - Config validation, all 7 value codecs × x86/x64, all 10 scan modes, `NaN` rejection, chunk overlap, guarded writes (`ScannerAndConfigTests`)
- **`Native.Tests` (`MSVC 19.44.35230.0` `x86` Release via `ctest`):** **1 / 1 passed (4/4 suites, `0.09 s`, `0` warnings)**
  - Masked signature scanner (unique, wildcard, ambiguous=2, zero, end-boundary, all-wildcard reject)
  - `FCA1` header validation fuzz cases
  - `TimerScaling` Models A–E & `InstantCraftGuard` single-fire duplicate blocking
  - Multi-thread atomic state & `InFlightGuard` drain barrier stress

## 3. Simulated / Integration Tests (`Integration.Tests`) — **PASS**
- **`IpcIntegrationTests` (`[Trait("Category", "SimulatedIntegration")]`):** **1 / 1 passed**
  - Real C# `IpcPipeClient` ↔ simulated `NamedPipeServerStream` (`HELLO`, `SET_MULTIPLIER`, `SHUTDOWN` round-trip).
  - *Note: This tests protocol transport only, NOT live `Forager.exe` gameplay.*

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

### 4.3 Full Scaling Benchmarks (1× to 100× & Instant) — **NOT RUN / PENDING PHASE 4**
- All hooks in `profiles/forager/forager-v4.1.9-x86.json` remain `verified: false`.
- Controlled live trials (repeated runs on a **dedicated test save copy** at `1×`, `2×`, `5×`, `10×`, `25×`, `50×`, `100×`, and `Instant`) MUST be executed after Phase 4 Ghidra/x32dbg dynamic timer verification confirms exact timer update points and completion behavior.
- Note for future runs: at 60 FPS (`16.67 ms`/frame), fast recipes saturate at the 1-frame floor (`max(ideal, 1/fps)`).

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
