# Forager Crafting Accelerator — Development Plan

This document breaks the full [AGENTS.md](./AGENTS.md) specification into **18 phases** and **126 atomic steps**.

**Commit strategy:** One git commit per completed step. Every step is scoped to a single reviewable change with a clear deliverable and a suggested Conventional Commit message. No implementation code is included here.

---

## Commit Workflow Rules

- Branch from `main` per phase (or work directly on feature branches and merge per phase).
- Complete **one step at a time**, verify its **Done When** criterion, then commit immediately.
- Use the suggested commit message (or adjust scope if project layout changes).
- Tag the completion of major milestones (`v0.1-prototype`, `v0.2-native-engine`, `v0.3-desktop-mvp`, `v1.0.0`).
- Never mix speculative offsets, unverified hooks, or unrelated refactors into a step's commit.
- Never claim a live-game verification step is complete unless executed against the actual `Forager.exe`.

---

## Overview

| Phase | Name | Steps | Milestone |
|---|---|---|---|
| 0 | Repository Setup & Environment Inspection | 7 | Environment baseline ready |
| 1 | Game Reconnaissance & Build Fingerprinting | 7 | Local build fully identified |
| 2 | Ecosystem Research & Backend Selection | 6 | Backend strategy decided |
| 3 | GameMaker YYC Analysis & Reverse-Engineering DB | 7 | Core runtime mapped |
| 4 | Crafting Lifecycle & Timer Discovery | 8 | Real timers verified |
| 5 | Solution Scaffolding & Build Infrastructure | 6 | Empty solution & build scripts ready |
| 6 | Core Library — Detection, Fingerprinting & Profiles | 8 | Version-safety foundation complete |
| 7 | Core Library — IPC Protocol, Config & Logging | 7 | Controller-to-native contract complete |
| 8 | Native Engine Foundations | 8 | MinHook, scanner & runtime layer ready |
| 9 | First Working Prototype (Single System) | 6 | `v0.1-prototype` — proven selective speedup |
| 10 | Complete Native Crafting Engine | 9 | `v0.2-native-engine` — all systems & instant mode |
| 11 | Built-in Memory Scanner & Guided Discovery | 7 | Full discovery tool implemented |
| 12 | Process Management & Safe Injection Layer | 6 | Reliable attach/detach lifecycle |
| 13 | Desktop App — Shell, Theme & Core Controls | 7 | `v0.3-desktop-mvp` — styled main window |
| 14 | Desktop App — Advanced Views & Live Integration | 8 | All diagnostics & real state wired |
| 15 | Automated Testing Suite | 7 | Unit & integration coverage passing |
| 16 | Live Game Validation & Benchmarking | 6 | Verified against real Forager |
| 17 | Packaging, Documentation & Release Readiness | 6 | `v1.0.0` distributable build |

---

## Phase 0 — Repository Setup & Environment Inspection

Goal: Prepare the git repository, conventions, and verify every required Windows toolchain and reverse-engineering dependency.

| Step | Task | Done When | Suggested Commit |
|---|---|---|---|
| 0.1 | Initialize git repository structure, `.gitignore` (Visual Studio, .NET, CMake, binaries, local dumps, save copies), and `.gitattributes` (line endings). | `git status` is clean and build/analysis artifacts are ignored. | `chore(repo): add .gitignore and .gitattributes` |
| 0.2 | Add root `README.md` stub summarizing project objective, strict non-speedhack scope, and link to `AGENTS.md` and `DEVELOPMENT.md`. | `README.md` exists and describes scope accurately. | `docs: add initial project README` |
| 0.3 | Create baseline `docs/` directory placeholders (`ARCHITECTURE.md`, `REVERSE_ENGINEERING.md`, `COMPATIBILITY.md`, `TESTING.md`). | All four documentation files exist with section outlines only. | `docs: scaffold core documentation outlines` |
| 0.4 | Inspect local Windows SDK, Visual Studio Build Tools, and MSVC x86/x64 toolchains; record versions and paths. | Findings captured in environment report (`docs/ENVIRONMENT.md`). | `chore(env): document Windows SDK and MSVC toolchain status` |
| 0.5 | Inspect CMake and .NET 10 LTS SDK installations (including WPF workload availability). | Exact versions or missing components appended to `docs/ENVIRONMENT.md`. | `chore(env): document CMake and .NET 10 SDK availability` |
| 0.6 | Inspect reverse-engineering tool availability (Ghidra, debugger, PE inspection tools, UndertaleModTool if applicable). | Tool paths/versions or missing items recorded in `docs/ENVIRONMENT.md`. | `chore(env): document reverse-engineering tool availability` |
| 0.7 | Locate local Forager installation (or confirm absence) and record any environment blockers and next steps. | `docs/ENVIRONMENT.md` finalized with complete readiness checklist. | `chore(env): record local Forager installation status` |

---

## Phase 1 — Game Reconnaissance & Build Fingerprinting

Goal: Strictly read-only inspection of the actual local `Forager.exe` and surrounding files. Modify no game files.

| Step | Task | Done When | Suggested Commit |
|---|---|---|---|
| 1.1 | Record `Forager.exe` path, file version info, product version, and detectable game version. | Metadata saved to `docs/RECONNAISSANCE.md`. | `docs(recon): record Forager executable location and version info` |
| 1.2 | Inspect PE headers: architecture (`x86` vs `x64`), PE timestamp, image size, subsystem, and section table. | Exact PE header summary added to `docs/RECONNAISSANCE.md`. | `docs(recon): document PE architecture and section metadata` |
| 1.3 | Compute SHA-256 hash of `Forager.exe` and SHA-256 hash of its `.text` section. | Hashes verified twice and recorded. | `docs(recon): record executable and .text SHA-256 hashes` |
| 1.4 | Check for `data.win` presence, size, SHA-256 hash, and GameMaker format metadata (VM vs YYC indicator). | `data.win` findings added to `docs/RECONNAISSANCE.md`. | `docs(recon): record data.win presence and hash` |
| 1.5 | Identify GameMaker runtime version and confirm whether build is YYC native code or VM bytecode. | Compilation model confirmed with supporting evidence. | `docs(recon): confirm GameMaker runtime and compilation model` |
| 1.6 | Enumerate loaded/bundled game modules, existing third-party DLLs (e.g., `version.dll`), and installed mods. | Module/mod inventory recorded (noting any proxy DLL conflicts). | `docs(recon): inventory bundled modules and existing mods` |
| 1.7 | Confirm target build architecture rule (x86 vs x64) for all future native components and finalize reconnaissance report. | Architecture decision explicitly signed off in `docs/RECONNAISSANCE.md`. | `docs(recon): finalize target architecture and build report` |

---

## Phase 2 — Ecosystem Research & Backend Selection

Goal: Study existing Forager modding/RE references and choose the primary and fallback backend architecture.

| Step | Task | Done When | Suggested Commit |
|---|---|---|---|
| 2.1 | Analyze `melogo5/forager-coop` (`native/`, `docs/`, build scripts, MinHook usage, DLL loading, GM runtime patterns) as technical reference only. | Key takeaways (no copied offsets) saved in `docs/RESEARCH.md`. | `docs(research): analyze forager-coop native hooking approach` |
| 2.2 | Analyze `AlejandroAkbal/Forager-Cheater-Mod` for mod structure, script loading, object access, and variable modification patterns. | Findings added to `docs/RESEARCH.md`. | `docs(research): document Forager-Cheater-Mod API patterns` |
| 2.3 | Analyze `CainDev/Forager-Mods` for additional official Mod API lifecycle and event interaction examples. | Findings added to `docs/RESEARCH.md`. | `docs(research): document CainDev mod API interaction patterns` |
| 2.4 | Document the Fast Crafting Workshop mod (`1974431336`) strictly as a functional outcome reference (zero dependency). | Desired behaviour baseline captured in `docs/RESEARCH.md`. | `docs(research): capture Fast Crafting functional reference` |
| 2.5 | Assess `UndertaleModTool` applicability given the confirmed YYC vs VM build type. | Clear capability boundary documented (read/inspect vs runtime edit). | `docs(research): assess UndertaleModTool applicability` |
| 2.6 | Evaluate Official Mod API vs Native YYC Runtime vs Guided Memory-Discovery backends and record automatic selection rules. | Decision matrix recorded in `docs/ARCHITECTURE.md`. | `docs(arch): finalize multi-backend selection strategy` |

---

## Phase 3 — GameMaker YYC Analysis & Reverse-Engineering DB

Goal: Build a verified, evidence-backed reverse-engineering database of the local GameMaker YYC runtime and object events. No invented offsets or symbols.

| Step | Task | Done When | Suggested Commit |
|---|---|---|---|
| 3.1 | Define the structured reverse-engineering database schema (name/purpose, RVA, signature, calling convention, args, return type, structs, xrefs, confidence, validation status). | Schema committed in `docs/REVERSE_ENGINEERING.md`. | `docs(re): define reverse-engineering database schema` |
| 3.2 | Perform string search for `gml_Object_*_Create_0`, `gml_Object_*_Step_0`, `gml_Object_*_Alarm_0`, and `gml_Script_*` references in the binary. | Raw string match inventory and xrefs cataloged. | `docs(re): catalog GML event and script name string references` |
| 3.3 | Investigate and verify candidate `RValue` layout and alignment against actual disassembly. | Evidence and confidence level recorded in DB. | `docs(re): document verified RValue structure layout` |
| 3.4 | Investigate and verify candidate `CInstance`, instance variable table, and built-in variable table structures. | Evidence and confidence level recorded in DB. | `docs(re): document CInstance and variable table structures` |
| 3.5 | Investigate and verify candidate `Variable_GetValue` / `Variable_SetValue` (or equivalent) routines and exact ABIs. | Calling convention, args, and return type verified from disassembly. | `docs(re): document runtime variable getter and setter routines` |
| 3.6 | Investigate instance lookup, object index mapping, and runtime object/event dispatch paths. | Call graph notes and RVAs recorded in DB. | `docs(re): map instance lookup and event dispatch paths` |
| 3.7 | Filter and shortlist all crafting-, furnace-, factory-, structure-, and queue-related object events from disassembly. | Candidate function table finalized with confidence levels. | `docs(re): shortlist crafting and production event functions` |

---

## Phase 4 — Crafting Lifecycle & Timer Discovery

Goal: Establish the exact production lifecycle and verified timer mechanism for every crafting category before writing hook code.

| Step | Task | Done When | Suggested Commit |
|---|---|---|---|
| 4.1 | Define the 9-stage production lifecycle template and verification checklist (start, resource check, consumption, timer init, progress update, completion eval, item output, queue advance, next item start). | Checklist documented in `docs/TIMER_DISCOVERY.md`. | `docs(timers): define production lifecycle investigation template` |
| 4.2 | Define the dynamic investigation protocol (baseline snapshot, start single item, timed wait, delta refine, pause/resume test, recipe switch, per-station vs global check, watchpoints). | Repeatable test procedure documented. | `docs(timers): document guided dynamic timer discovery workflow` |
| 4.3 | Trace and verify **Workbench crafting** lifecycle and timer model (progress accumulation / countdown / timestamp / frame counter / shared function). | Verified evidence report completed (or blocker logged). | `docs(timers): document workbench crafting timer mechanism` |
| 4.4 | Trace and verify **Forge and furnace** production lifecycle and timer model. | Verified evidence report completed (or blocker logged). | `docs(timers): document forge and furnace timer mechanism` |
| 4.5 | Trace and verify **Factory and industrial production** lifecycle and timer model. | Verified evidence report completed (or blocker logged). | `docs(timers): document industrial production timer mechanism` |
| 4.6 | Trace and verify **Automated production structures** lifecycle and timer model. | Verified evidence report completed (or blocker logged). | `docs(timers): document automated structure timer mechanism` |
| 4.7 | Trace and verify **Queued crafting operations** progression and timer handoff. | Verified evidence report completed (or blocker logged). | `docs(timers): document queued crafting progression mechanism` |
| 4.8 | Verify shared vs isolated routines and confirm exact mathematical scaling transformations (and safe instant-completion trigger points) per category. | Final timer discovery matrix signed off in `docs/TIMER_DISCOVERY.md`. | `docs(timers): finalize scaling and instant-mode matrix` |

---

## Phase 5 — Solution Scaffolding & Build Infrastructure

Goal: Set up the clean modular directory layout, solution files, CMake configuration, and build scripts — no business logic yet.

| Step | Task | Done When | Suggested Commit |
|---|---|---|---|
| 5.1 | Create the directory layout under `src/`, `profiles/`, `tools/`, `tests/`, and `scripts/` matching the agreed modular architecture. | All project folders created cleanly. | `chore(layout): scaffold modular solution directory structure` |
| 5.2 | Create `ForagerCraftingAccelerator.sln` and skeleton .NET 10 projects (`Core`, `Desktop`, `Core.Tests`, `Integration.Tests`). | Solution file loads and project references point inward cleanly. | `chore(dotnet): scaffold solution and .NET 10 project files` |
| 5.3 | Create root CMake configuration for `src/Native/` targeting C++20, MSVC, Windows SDK, and configurable `x86`/`x64` architecture. | CMake configure design supports detected game architecture. | `chore(native): add CMake C++20 build configuration` |
| 5.4 | Integrate MinHook dependency setup into `src/Native/MinHook/` (vendored or FetchContent with pinned version). | Dependency strategy locked and reproducible. | `chore(native): integrate pinned MinHook dependency` |
| 5.5 | Create `scripts/build.ps1` orchestrating architecture-matched native + managed builds and test execution. | Script interface supports `-Arch`, `-Configuration`, and `-SkipTests`. | `chore(scripts): add unified PowerShell build script` |
| 5.6 | Create `scripts/package.ps1` skeleton for staging desktop app, native DLLs, config, profiles, and docs. | Packaging layout specification defined in script. | `chore(scripts): add staging and packaging script skeleton` |

---

## Phase 6 — Core Library: Detection, Fingerprinting & Version Profiles

Goal: Implement reusable, UI-independent C# game detection, PE fingerprinting, JSON version profiles, and backup/recovery utilities.

| Step | Task | Done When | Suggested Commit |
|---|---|---|---|
| 6.1 | Define `Core/ProcessDiscovery` models and service for discovering running `Forager.exe` processes and manual selection. | Discovers PID, path, window title, and handles zero/multiple instances. | `feat(core): add Forager process discovery service` |
| 6.2 | Implement architecture detection (`IsWow64Process2` / PE machine inspection) preventing x64-into-x86 mismatches. | Accurately distinguishes x86 vs x64 target processes and OS. | `feat(core): add target PE architecture detection` |
| 6.3 | Implement executable metadata reader (version info, PE timestamp, image size, loaded modules, third-party DLL check). | Produces structured `GameBuildInfo` record for any local executable. | `feat(core): add PE metadata and module inspection` |
| 6.4 | Implement SHA-256 fingerprinting for executable, `.text` section, and optional `data.win`. | Hashes match independent verification tools identically. | `feat(core): add exe, .text, and data.win SHA-256 fingerprinting` |
| 6.5 | Define `profiles/forager/` JSON schema covering version, arch, hashes, modules, signatures, expected bytes, RVAs, hook locations, runtime, and notes. | Schema documented and validated cleanly. | `feat(profiles): define JSON version profile schema` |
| 6.6 | Implement `VersionProfileLoader` and strict matcher that rejects hash/arch/signature mismatches and flags unknown builds safely. | Unknown builds never select an incompatible profile. | `feat(profiles): add version profile loader and strict matcher` |
| 6.7 | Implement file backup, SHA-256 manifest, verification, and restore utility (for any future persistent change, though runtime-only is preferred). | Backup/verify/restore cycle guards original files completely. | `feat(core): add verified file backup and restoration utility` |
| 6.8 | Implement `Core/GameDetection` compatibility report generator combining build info, mod/DLL conflicts, backend choice, and profile match status. | Produces honest status (`NotDetected`, `Detected`, `Compatible`, `UnsupportedBuild`). | `feat(core): add game compatibility report generator` |

---

## Phase 7 — Core Library: IPC Protocol, Config & Logging

Goal: Establish the versioned, length-prefixed Named Pipe contract, settings persistence, and structured diagnostics logging.

| Step | Task | Done When | Suggested Commit |
|---|---|---|---|
| 7.1 | Define versioned IPC message envelope (protocol version, PID, game fingerprint, command opcode, payload, status, error details). | Shared specification documented for both C# and C++. | `feat(ipc): define versioned IPC message contract` |
| 7.2 | Implement all IPC command DTOs (`HELLO`, `GET_STATUS`, `GET_GAME_INFO`, `SET_MULTIPLIER`, `SET_CATEGORY_MULTIPLIER`, `SET_INSTANT_MODE`, `ENABLE_HOOK`, `DISABLE_HOOK`, `GET_HOOK_STATUS`, `RESTORE`, `SHUTDOWN`). | All 11 commands serialize/deserialize deterministically. | `feat(ipc): add IPC command and response models` |
| 7.3 | Implement length-prefixed framing with strict size limits and validation against truncated/malformed packets. | Oversized or malformed payloads return error cleanly without throwing unhandled exceptions. | `feat(ipc): add length-prefixed framing and packet validation` |
| 7.4 | Implement Named Pipe client with local-user security descriptor, timeouts, reconnect awareness, and clean disposal. | Handles server absence, disconnect, and game exit gracefully. | `feat(ipc): add Named Pipe client with safe lifecycle handling` |
| 7.5 | Implement `Core/Configuration` models for presets (1×, 2×, 5×, 10×, 25×, 50×, 100×, custom, instant), per-category toggles/multipliers, and validation rules. | Rejects invalid/negative/NaN multipliers; persists user preferences cleanly. | `feat(core): add validated accelerator configuration store` |
| 7.6 | Implement `Core/Logging` structured logger with severity levels, ring-buffer feed for UI display, and optional rotating file output. | Never logs sensitive data; thread-safe for async UI consumption. | `feat(core): add structured diagnostic logger` |
| 7.7 | Add shared multiplier/timer-transformation math helper in `Core` (for UI preview, validation, and unit testing). | Supports progress accumulation, countdown, duration, and timestamp models. | `feat(core): add crafting-time scaling math utilities` |

---

## Phase 8 — Native Engine Foundations

Goal: Build the safe, reusable C++20 native foundation inside `src/Native/` with zero hardcoded absolute addresses and zero global timing API hooks.

| Step | Task | Done When | Suggested Commit |
|---|---|---|---|
| 8.1 | Implement native logging ring buffer and lightweight debug output (strictly excluded from high-frequency hook hot paths). | Zero-allocation fast path confirmed for hook telemetry. | `feat(native): add lightweight native diagnostic logger` |
| 8.2 | Implement module-base discovery and PE `.text` section bounds helper (`RuntimeAnalysis`). | Safely resolves base address and readable/executable section bounds. | `feat(native): add module and PE section bounds resolver` |
| 8.3 | Implement masked byte-pattern scanner (`SignatureScanner`) with function-boundary and call-site checks. | Fails safely when signature matches zero or multiple incompatible locations. | `feat(native): add validated masked signature scanner` |
| 8.4 | Implement native JSON profile parser/validator matching the `profiles/forager/` schema. | Rejects mismatched arch, exe hash, or `.text` hash before hooking. | `feat(native): add native version profile validation` |
| 8.5 | Implement MinHook lifecycle wrapper (`HookManager`) tracking installed hooks, trampolines, enable/disable state, and full rollback. | Guarantees original bytes/trampolines restored cleanly on disable or detach. | `feat(native): add MinHook lifecycle manager` |
| 8.6 | Implement native Named Pipe IPC server mirroring the C# length-prefixed versioned protocol with local security descriptor and malformed-message safety. | Survives fuzz/truncated messages without crashing the host process. | `feat(native): add Named Pipe IPC server` |
| 8.7 | Implement thread-safe atomic runtime state (`std::atomic`) for global multiplier, per-category enabled flags/multipliers, and instant mode flag. | Lock-free reads on hook hot path; safe live updates from IPC thread. | `feat(native): add atomic runtime multiplier state` |
| 8.8 | Implement verified GameMaker runtime structure/helper definitions (`GameMakerRuntime`) strictly from Phase 3 DB entries (no unverified offsets). | Compiles cleanly for target architecture with ABI static assertions. | `feat(native): add verified GameMaker runtime definitions` |

---

## Phase 9 — First Working Prototype (Single Crafting System)

Goal: Deliver Stage 3 — prove real, selective crafting acceleration on **one** verified crafting system at 2× and 5× while unrelated gameplay remains unchanged.

| Step | Task | Done When | Suggested Commit |
|---|---|---|---|
| 9.1 | Create initial verified version profile JSON in `profiles/forager/` for the detected build using Phase 1 hashes and Phase 4 signature/RVA data. | Profile passes strict hash and signature validation. | `feat(profiles): add initial verified profile for primary target build` |
| 9.2 | Implement `TimerHooks` strategy for the first verified crafting system matching its actual timer model and exact verified ABI. | Original function preserved and called per ABI rules. | `feat(native): implement prototype hook for first crafting system` |
| 9.3 | Implement safe runtime multiplier scaling (starting with 1×, 2×, 5×) with NaN/zero/overflow guards and monotonic continuity. | Multiplier changes live without restarting game. | `feat(native): add selective delta/timer scaling for prototype` |
| 9.4 | Wire prototype DLL entry point (`DllMain` minimal init -> worker thread -> IPC server -> wait for safe shutdown). | No loader-lock deadlocks or heavy work inside `DllMain`. | `feat(native): wire minimal DLL entry and worker thread` |
| 9.5 | Build minimal CLI diagnostic harness (`tools/diagnostics/`) to send `HELLO`, `ENABLE_HOOK`, `SET_MULTIPLIER`, `RESTORE`, and `SHUTDOWN` over IPC. | End-to-end control of prototype DLL works without UI. | `feat(tools): add IPC diagnostic CLI harness` |
| 9.6 | Validate prototype against actual Forager (or record blocker if exe unavailable): measure 1× vs 2× vs 5× crafting time and confirm movement/combat/day-night unchanged. Tag `v0.1-prototype` once verified. | Measured results honestly recorded in `docs/TESTING.md`. | `test(prototype): record single-system 2x and 5x validation results` |

---

## Phase 10 — Complete Native Crafting Engine

Goal: Extend the verified native engine to all supported categories, full multiplier range, safe instant crafting, and bulletproof lifecycle/recovery.

| Step | Task | Done When | Suggested Commit |
|---|---|---|---|
| 10.1 | Implement **Workbench crafting** hook and category filter bound to atomic state. | Independently toggleable and scalable. | `feat(native): add workbench crafting hook` |
| 10.2 | Implement **Forge and furnace** hook and category filter bound to atomic state. | Independently toggleable and scalable. | `feat(native): add forge and furnace production hook` |
| 10.3 | Implement **Factory and industrial production** hook and category filter bound to atomic state. | Independently toggleable and scalable. | `feat(native): add industrial production hook` |
| 10.4 | Implement **Automated production structures** hook and category filter bound to atomic state. | Independently toggleable and scalable. | `feat(native): add automated production structures hook` |
| 10.5 | Implement **Queued crafting operations** hook/filter ensuring clean handoff to the next queued item. | Queue items accelerate cleanly with no skipped or stuck slots. | `feat(native): add crafting queue acceleration support` |
| 10.6 | Implement full preset & custom multiplier support (`1×`, `2×`, `5×`, `10×`, `25×`, `50×`, `100×`, custom) with stability clamping and telemetry counters. | All ranges behave monotonically without skipping completion guards. | `feat(native): support full multiplier presets and custom values` |
| 10.7 | Implement safe **Instant Crafting** mode invoking/allowing original completion logic exactly once (preserving resource consumption, output, queues, events, bookkeeping). | Zero duplicate items, negative resources, broken queues, or infinite loops. | `feat(native): implement safe single-fire instant crafting mode` |
| 10.8 | Implement `RESTORE` command, full hook removal, in-flight call counter/drain barrier before DLL unload, and unexpected game-exit handling. | Clean detach never unloads DLL while game threads execute hook code. | `feat(native): add safe hook restoration and unload drain barrier` |
| 10.9 | Audit native codebase to verify zero global timing API hooks (`QPC`, `GetTickCount*`, `timeGetTime`) and measure per-call hook overhead. Tag `v0.2-native-engine`. | Audit notes and overhead measurements logged in `docs/TESTING.md`. | `chore(native): verify no global timer hooks and record overhead` |

---

## Phase 11 — Built-in Memory Scanner & Guided Discovery

Goal: Implement the secondary Cheat-Engine-style value scanner and guided workflow for discovering/validating candidate timers on future builds.

| Step | Task | Done When | Suggested Commit |
|---|---|---|---|
| 11.1 | Implement memory region enumerator (`VirtualQueryEx`) selecting committed readable regions and skipping inaccessible/guard pages. | Safe read-only region list generated for target PID. | `feat(scanner): add safe committed memory region enumerator` |
| 11.2 | Implement chunked aligned reader (`ReadProcessMemory`) with cancellation token and progress/duration reporting. | Never blocks caller; cleanly handles partial-read failures. | `feat(scanner): add chunked cancellable process memory reader` |
| 11.3 | Implement value type codecs for all 7 types (`Byte`, `Int16`, `Int32`, `Int64`, `Float`, `Double`, `Pointer`). | Round-trip encode/decode accurate across x86 and x64 pointer widths. | `feat(scanner): add multi-type value codecs` |
| 11.4 | Implement all 10 scan modes (`Unknown`, `Exact`, `Increased`, `Decreased`, `Changed`, `Unchanged`, `Between`, `EqualPrevious`, `GreaterPrevious`, `LessPrevious`). | Sequential narrowing scans preserve accurate candidate sets. | `feat(scanner): implement all scan and refinement modes` |
| 11.5 | Implement candidate bookmark / watch list model with live read refresh and clear separation between raw temporary addresses and verified profiles. | Watch items display current values and flag stale addresses on restart. | `feat(scanner): add memory watch list and bookmark model` |
| 11.6 | Implement explicit user-gated write operation (`WriteProcessMemory` / `VirtualProtectEx` / `FlushInstructionCache` where needed) — disabled by default. | Read-only default strictly enforced; writes require explicit action. | `feat(scanner): add explicit guarded memory write support` |
| 11.7 | Implement guided timer-discovery workflow helper (step prompts: idle baseline -> craft start -> wait -> refine -> pause -> resume -> recipe check -> scope check). | Exports candidate evidence JSON for promoting into a version profile. | `feat(scanner): add guided timer discovery workflow helper` |

---

## Phase 12 — Process Management & Safe Injection Layer

Goal: Implement reliable, architecture-checked process launching, attachment, DLL loading, verification, and detachment.

| Step | Task | Done When | Suggested Commit |
|---|---|---|---|
| 12.1 | Evaluate and finalize safest DLL loading strategy for target build (official mod loader vs launcher-controlled native loader vs `version.dll` proxy). | Design documented with tradeoff rationale in `docs/ARCHITECTURE.md`. | `docs(arch): finalize native DLL loading mechanism` |
| 12.2 | Implement architecture-matched native injector (`src/Native/Injector/`) operating strictly on the selected Forager PID. | Refuses non-Forager targets and mismatched x86/x64 binaries. | `feat(injector): add architecture-checked targeted DLL loader` |
| 12.3 | (If proxy loading is required) Implement forwarding `version.dll` proxy with real system export forwarding and conflict detection refusing to overwrite third-party DLLs. | Existing third-party `version.dll` detected and reported without overwrite. | `feat(injector): add safe export-forwarding proxy option with conflict guard` |
| 12.4 | Implement post-injection verification waiting for IPC `HELLO` handshake and matching PID/fingerprint before marking state as `Attached`. | Never reports `Attached` solely from `LoadLibrary` return value. | `feat(core): add IPC handshake verification on attach` |
| 12.5 | Implement optional "Launch Forager" workflow from the app with configurable path detection and safe attach-on-ready flow. | Launches cleanly and waits for valid process window/module init. | `feat(core): add launch-and-attach process workflow` |
| 12.6 | Implement graceful detach, `RESTORE` + `SHUTDOWN` sequencing, crash/exit detection, and state cleanup. | App recovers cleanly when game is closed externally mid-session. | `feat(core): add graceful detach and unexpected-exit recovery` |

---

## Phase 13 — Desktop App: Shell, Theme & Core Controls

Goal: Build the polished dark-themed WPF / .NET 10 / MVVM desktop frontend displaying only confirmed native state.

| Step | Task | Done When | Suggested Commit |
|---|---|---|---|
| 13.1 | Configure MVVM foundation (`CommunityToolkit.Mvvm`), DI container, and application lifecycle in `src/Desktop/`. | App launches cleanly and shuts down detached from game. | `feat(desktop): configure WPF MVVM shell and DI container` |
| 13.2 | Create dark theme resource dictionaries (colors, minimalist layout tokens, typography, button/toggle/card styles, subtle transition animations). | Consistent modern dark theme applied across all base controls. | `feat(desktop): add dark theme design system and styles` |
| 13.3 | Build header/status panel showing real game status (`Not detected`, `Detected`, `Attached`, `Compatible`, `Unsupported build`), detected version, and `Forager.exe` process selector. | Indicators update strictly from verified detection/IPC state. | `feat(desktop): add live game status and process selector panel` |
| 13.4 | Build speed preset selector (`1×`, `2×`, `5×`, `10×`, `25×`, `50×`, `100×`), validated custom multiplier input, and `Instant Crafting` toggle. | Invalid custom input shows clear inline feedback without crashing. | `feat(desktop): add speed presets, custom multiplier, and instant toggle` |
| 13.5 | Build independent system control toggles (Workbench, Forge & Furnace, Industrial, Automated, Crafting Queues) with optional per-category multiplier override. | Toggles reflect confirmed native ACK state, not optimistic UI flags. | `feat(desktop): add independent crafting system controls` |
| 13.6 | Build main action bar (`Attach to Forager`, `Detach`, `Apply Settings`, `Restore Original Behaviour`, optional `Launch Forager`). | Buttons enable/disable accurately according to current state machine. | `feat(desktop): add main attach, apply, and restore controls` |
| 13.7 | Wire `MainViewModel` to core process discovery, profile matching, injector, and IPC services end-to-end. Tag `v0.3-desktop-mvp`. | UI contains zero hardcoded memory offsets; all actions hit real services. | `feat(desktop): wire main view model to core and IPC services` |

---

## Phase 14 — Desktop App: Advanced Views & Live Integration

Goal: Complete all Advanced section tools so users and reverse engineers have full transparency and discovery capability.

| Step | Task | Done When | Suggested Commit |
|---|---|---|---|
| 14.1 | Build tabbed/collapsible Advanced navigation layout keeping the main screen uncluttered. | Smooth switching between main view and advanced panels. | `feat(desktop): add Advanced section navigation layout` |
| 14.2 | Build **Memory Scanner** view (type selector, scan mode, value inputs, async First/Next/Reset scan, cancel, duration & count display, results table). | Scans execute off the UI thread and support cancellation. | `feat(desktop): add interactive Memory Scanner view` |
| 14.3 | Build **Memory Watch List** view (bookmark candidates, live refresh, label notes, explicit confirmation gate for any manual write). | Raw addresses clearly marked session-temporary. | `feat(desktop): add Memory Watch List view` |
| 14.4 | Build **Hook Information** view showing live `GET_HOOK_STATUS` details (hook name, RVA, signature status, active/inactive, call count). | Reflects real native hook state only. | `feat(desktop): add live Hook Information panel` |
| 14.5 | Build **Game Build Information** view (exe path, arch, PE timestamp, image size, exe/`.text`/`data.win` hashes, runtime version, loaded modules, mod conflicts). | Matches `Core` build info accurately with copy-to-clipboard support. | `feat(desktop): add Game Build Information panel` |
| 14.6 | Build **Compatibility Report** view explaining profile match/mismatch, backend selected, and actionable guidance for unsupported builds. | Clearly warns before any unsafe action; offers export report. | `feat(desktop): add Compatibility Report panel` |
| 14.7 | Build **Debug Logging** view bound to the structured ring-buffer logger with severity filter, pause, clear, and save-to-file. | Live IPC/hook/scanner events appear without UI jank. | `feat(desktop): add live Debug Logging panel` |
| 14.8 | Add UI polish pass: keyboard accessibility, clear confirmation prompt for Instant Mode/Restore, window sizing, and error toast notifications. | Every failure mode surfaces an actionable message. | `feat(desktop): polish accessibility, errors, and confirmations` |

---

## Phase 15 — Automated Testing Suite

Goal: Build repeatable automated tests covering every core invariant and clearly separated from live game tests.

| Step | Task | Done When | Suggested Commit |
|---|---|---|---|
| 15.1 | Add `Core.Tests` unit tests for multiplier presets, custom multiplier validation, edge cases (0, negative, NaN, overflow), and timer transformations. | All math/scaling tests pass. | `test(core): add unit tests for multiplier and timer math` |
| 15.2 | Add `Core.Tests` unit tests for IPC message serialization, length-prefixed framing, version mismatch, truncated packets, and oversized payload rejection. | All IPC framing/validation tests pass. | `test(core): add unit tests for IPC serialization and framing` |
| 15.3 | Add `Core.Tests` unit tests for version fingerprinting, JSON profile loading, hash mismatch rejection, and architecture mismatch guards. | Unknown/incompatible builds are always rejected. | `test(core): add unit tests for fingerprinting and profile matching` |
| 15.4 | Add `Core.Tests` unit tests for backup creation, SHA-256 verification, corrupted-backup detection, and safe restoration. | Full rollback path verified on temp fixtures. | `test(core): add unit tests for backup and restoration` |
| 15.5 | Add `Core.Tests` unit tests for invalid configuration handling and memory scanner value codecs/comparison predicates. | Invalid configs fail cleanly; all 7 types × 10 modes verified. | `test(core): add unit tests for config validation and scanner logic` |
| 15.6 | Add `Native.Tests` C++ unit tests for masked signature scanning (0 match, 1 match, multi-match ambiguity), atomic state concurrency, and IPC parser fuzzing. | Zero crashes under malformed inputs or race checks. | `test(native): add native tests for signatures, atomics, and IPC` |
| 15.7 | Add `Integration.Tests` end-to-end mock-host tests verifying C# client ↔ native pipe server commands, reconnects, and clean shutdown. | Clearly labelled as simulated/integration tests in test output. | `test(integration): add C# to native Named Pipe integration tests` |

---

## Phase 16 — Live Game Validation & Benchmarking

Goal: Execute real, repeated-trial validation against the actual Forager executable and record honest results (never fabricate results if exe is absent).

| Step | Task | Done When | Suggested Commit |
|---|---|---|---|
| 16.1 | Prepare a dedicated test save **copy** (never touching primary saves) with resources and built stations for every supported category. | Test save setup documented in `docs/TESTING.md`. | `docs(testing): document controlled live-game test environment` |
| 16.2 | Benchmark **average production times** over repeated trials at `1×`, `2×`, `5×`, `10×`, `25×`, `50×`, `100×`, and `Instant` for each supported crafting system. | Raw + averaged timing tables recorded in `docs/TESTING.md`. | `test(live): record crafting scaling benchmarks from 1x to instant` |
| 16.3 | Verify non-interference: player movement, attack speed, mining, combat, enemy AI, NPC behaviour, animations, day/night cycle, weather, physics, and UI animations remain at 1×. | Independent measurements logged for every non-crafting system. | `test(live): verify non-crafting game systems remain unaffected` |
| 16.4 | Verify integrity: exact-once resource consumption, exact-once output generation, queue progression, simultaneous multi-station operation, and save-reload continuity. | All integrity checks pass (or bugs filed and fixed first). | `test(live): verify resource, output, queue, and save integrity` |
| 16.5 | Verify detach, `Restore Original Behaviour`, clean restart, and native hook overhead measurements (no continuous full-memory scan during play). | Zero residual corruption or crashes across repeated attach/detach cycles. | `test(live): verify detach recovery and hook overhead` |
| 16.6 | Fix any reproducible bugs discovered during live testing (one focused commit per fix, plus regression test update) and finalize test report separating automated, simulated, and live results. | All Definition of Done checks honestly verified. | `docs(testing): finalize verified live and automated test report` |

---

## Phase 17 — Packaging, Documentation & Release Readiness

Goal: Produce a clean, reversible, documented Windows distribution package.

| Step | Task | Done When | Suggested Commit |
|---|---|---|---|
| 17.1 | Complete `scripts/package.ps1` to bundle desktop executable, architecture-matched native DLLs/injector, default config, verified JSON profiles, and documentation. | Clean release archive builds reproducibly from one command. | `chore(release): finalize Windows packaging script` |
| 17.2 | Complete `docs/ARCHITECTURE.md` with final system diagram, IPC flow, threading model, and safety boundaries. | Accurately reflects shipped codebase. | `docs(arch): finalize architecture documentation` |
| 17.3 | Complete `docs/COMPATIBILITY.md` listing supported builds, exact hashes, known limitations, third-party DLL conflicts, and workflow for adding new game versions. | No undocumented assumptions remain. | `docs(compat): finalize version compatibility guide` |
| 17.4 | Update root `README.md` with features, installation instructions, usage guide, uninstallation instructions, recovery instructions, and save-backup recommendation. | New user can install, run, detach, and uninstall cleanly. | `docs: finalize README with install, uninstall, and recovery guides` |
| 17.5 | Run clean-machine / fresh-folder smoke check of packaged artifacts (verify SHA-256 checksums, profile loading, graceful `Not detected` / `Unsupported build` UX). | Release artifact verified intact before tagging. | `chore(release): verify packaged artifacts and checksums` |
| 17.6 | Add `CHANGELOG.md` summarizing milestone achievements and known limitations; tag `v1.0.0`. | Ready for release. | `chore(release): prepare v1.0.0 changelog and release notes` |

---

## Final Definition of Done Checklist

Cross-check before declaring the project complete:

- [ ] Open Forager and launch Forager Crafting Accelerator.
- [ ] Automatically detect and attach to the running `Forager.exe` process.
- [ ] Select `2×`, `5×`, `10×`, `25×`, `50×`, or `100×` crafting speed (plus custom multiplier).
- [ ] Enable safe instant crafting.
- [ ] Toggle independent crafting systems while playing.
- [ ] Change multipliers live without restarting Forager.
- [ ] Verify crafting accelerates without accelerating player movement or global game time.
- [ ] Detach cleanly and return to normal gameplay.
- [ ] Restart Forager with zero file or save corruption.
