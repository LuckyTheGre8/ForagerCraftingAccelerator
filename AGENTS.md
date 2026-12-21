# FORAGER CRAFTING ACCELERATOR
## Technical Product Specification & Engineering Master Prompt

You are acting as a principal Windows systems programmer, game reverse engineer, C/C++ developer, and software architect.

Your task is to research, design, implement, compile, and test a dedicated Windows application named **Forager Crafting Accelerator**.

This application must provide precise, independently configurable crafting-speed manipulation for Forager.

The goal is to outperform Cheat Engine's generic Speedhack for this specific use case.

Do not simply speed up the entire game. Find and manipulate the actual crafting and production mechanisms.

This is a real engineering project. Build working source code, implement the underlying mechanisms, run tests, and deliver a functional application.

---

# 1. CORE OBJECTIVE

Develop a standalone application that attaches to a running Forager process and accelerates crafting and production timers independently of global game time.

The application must offer:

### Speed presets

- 1× — Original game speed
- 2×
- 5×
- 10×
- 25×
- 50×
- 100×
- Custom multiplier
- Instant crafting

Allow the user to change the multiplier while the game is running.

### Independent controls

The following systems must be separately configurable:

1. Workbench crafting.
2. Forge and furnace production.
3. Factory and other industrial production.
4. Automated production structures.
5. Queued crafting operations.
6. All supported crafting systems.

Do not assume all these systems share the same timer implementation. Discover their actual implementations first.

### What must NOT be accelerated

Unless explicitly selected by the user:

- Player movement.
- Player attack speed.
- Mining.
- Combat.
- Enemy AI.
- NPC behaviour.
- Animations.
- Day/night cycles.
- Weather.
- General physics.
- UI animations.
- Global game time.

A 10× crafting multiplier must not become a 10× game-speed multiplier.

---

# 2. GAME ENGINE AND REVERSE-ENGINEERING ASSUMPTIONS

Forager is a GameMaker game.

Important reference: community reverse-engineering work on Forager version 4.1.9 identifies it as a GameMaker YYC build, where GML is compiled into native machine code.

Reference project:

https://github.com/melogo5/forager-coop

Study this project's:

- native/
- docs/
- build scripts
- MinHook implementation
- DLL loading strategy
- GameMaker runtime interaction

The project demonstrates native Windows hooking using MinHook. Use it as a technical reference, not as a source of assumed offsets or ready-made crafting addresses.

Do not assume that UndertaleModTool can directly edit Forager's runtime logic.

UndertaleModTool is useful for inspecting GameMaker data files and supported VM bytecode, but its YYC support does not mean it can edit compiled native GML code.

Reference:

https://github.com/UnderminersTeam/UndertaleModTool

## First task: identify the user's actual game build

Before implementation, detect:

- Forager.exe location.
- Executable version information.
- Game version, if available.
- PE architecture: x86 or x64.
- PE timestamp.
- Image size.
- Module information.
- SHA-256 of the executable.
- SHA-256 of the executable's .text section.
- data.win presence and hash.
- GameMaker runtime information.
- Loaded game modules.
- Existing third-party DLLs.
- Existing Forager modifications.

Do not assume the user's game is version 4.1.9 merely because community documentation uses it.

Determine the actual architecture from the local executable.

Build native components for the detected target architecture.

If the target is 32-bit, build the native hook DLL and injector for x86. Do not attempt to load a 64-bit DLL into a 32-bit process.

If the executable uses YYC, use native reverse engineering.

If another build uses VM bytecode, investigate whether UndertaleModTool or the official mod API provides a better solution.

---

# 3. RESEARCH EXISTING FORAGER MODDING IMPLEMENTATIONS

Before building a custom native solution, investigate the existing Forager modding ecosystem.

Use these resources:

### Native reverse engineering

https://github.com/melogo5/forager-coop

Study how the project interacts with the native GameMaker runtime.

### Existing Forager Mod API implementations

https://github.com/AlejandroAkbal/Forager-Cheater-Mod

https://github.com/CainDev/Forager-Mods

Understand:

- How mods are structured.
- How mod scripts are loaded.
- How existing game functionality is accessed.
- How object variables are modified.
- How existing objects and events are interacted with.

### Existing fast crafting behaviour

https://steamcommunity.com/sharedfiles/filedetails/?id=1974431336

The Fast Crafting mod describes a configuration in which all items craft in one second.

Use this as a functional reference for the intended outcome, not as a dependency.

I want an independently built solution, not an application that requires me to download and install that Workshop mod.

## Backend selection

Investigate whether Forager's official mod API can implement configurable crafting acceleration.

If it can provide the necessary access to existing crafting timers, use the official API as the preferred lightweight implementation.

If the API is insufficient, implement a native runtime backend.

The application should support multiple backends if practical:

- Official Mod API backend.
- Native YYC runtime backend.
- Guided memory-discovery backend.

Select the most reliable backend automatically after analyzing the game.

---

# 4. UNDERSTAND GAME MAKER YYC INTERNALLY

This is a critical engineering requirement.

Forager's YYC implementation means game logic is compiled into machine code.

Investigate the native executable using:

- Ghidra.
- x86/x64 disassembly.
- Function call graphs.
- String cross-references.
- Runtime symbol analysis.
- Dynamic debugging.
- Memory inspection.

Ghidra:

https://github.com/NationalSecurityAgency/ghidra

MinHook:

https://github.com/TsudaKageyu/minhook

Investigate GameMaker runtime structures and functions, including potential implementations of:

- RValue.
- CInstance.
- Instance variable tables.
- Built-in variable tables.
- Variable_GetValue.
- Variable_SetValue.
- Native GML event functions.
- GameMaker instance lookup.
- Runtime object and event dispatch.

These are investigation targets, not assumed addresses or guaranteed ABI definitions. Verify every structure and function against the actual executable.

## Important reverse-engineering lead

Investigate whether native functions retain references to names resembling:

- gml_Object_*_Create_0
- gml_Object_*_Step_0
- gml_Object_*_Alarm_0
- gml_Script_*

Search the executable for GameMaker function-name strings and inspect their cross-references.

Use them to identify potential native implementations of object events.

Do not assume that a function name alone proves its purpose. Confirm its behaviour through disassembly and runtime observation.

Create a reverse-engineering database containing:

- Function name or identified purpose.
- Module-relative address.
- Function signature.
- Calling convention.
- Relevant arguments.
- Return type.
- Related structures.
- Cross-references.
- Confidence level.
- Validation results.

No invented symbols, structure offsets, or addresses.

---

# 5. DISCOVER THE ACTUAL CRAFTING TIMER

This is the most important component.

Find the exact code responsible for advancing crafting progress.

Do not simply search for a variable with a name containing "timer".

For every supported crafting system, establish the complete production lifecycle:

1. Crafting begins.
2. Required resources are checked.
3. Resources are consumed.
4. A production duration or timer is initialized.
5. Progress is updated.
6. The completion condition is evaluated.
7. The resulting item is produced.
8. The queue advances, if applicable.
9. The next item begins production.

Determine which of these stages controls actual production speed.

Investigate possible timing implementations:

### A. Progress accumulation

For example:

progress += elapsed_time;

In this case, identify the exact progress update routine and determine whether the elapsed-time increment can be scaled only for crafting.

### B. Countdown timers

For example:

remaining_time -= elapsed_time;

Determine whether the countdown belongs to an individual crafting station or a shared timing system.

### C. Absolute timestamps

A timer might store a future completion timestamp.

Determine how the deadline is calculated and how it can be shortened while preserving other time-dependent systems.

### D. Frame-based counters

Some systems may update through frame counters or GameMaker alarms rather than elapsed wall-clock time.

Determine whether the production counter can be modified independently.

### E. Shared production functions

Multiple crafting stations might call the same compiled function.

Identify whether a shared function can be safely hooked with filtering based on the relevant station instance or production state.

## Dynamic investigation

Implement a guided discovery workflow using memory snapshots and controlled gameplay.

For example:

- Capture memory while no crafting is active.
- Start crafting one known item.
- Wait for a fixed interval.
- Capture memory again.
- Refine values that increased or decreased.
- Pause crafting and check whether the candidate stops changing.
- Restart crafting and check whether the candidate resumes changing.
- Test the candidate against another recipe.
- Check whether it is per-station or global.

Investigate:

- Float values.
- Double values.
- Signed and unsigned integers.
- 64-bit counters.
- Pointers.
- Absolute timestamps.
- Per-instance variables.

Use hardware watchpoints or debugger-supported write tracing where practical.

A candidate must not be labelled a crafting timer until its behaviour has been independently verified.

Produce a report identifying the timer implementation for every supported system.

---

# 6. NATIVE RUNTIME HOOKING ENGINE

For YYC builds, develop an in-process native hooking backend.

Preferred technologies:

- C++20.
- Windows SDK.
- MSVC.
- MinHook.
- CMake.
- Ghidra for reverse engineering.

Use the correct x86 or x64 build configuration based on the actual game executable.

## Hooking strategy

The preferred approach is to hook a verified crafting-progress function or an appropriately filtered runtime routine.

Use MinHook to install function hooks and manage trampolines.

Potential strategies:

1. Hook the specific native crafting update function.
2. Hook a shared production function and filter calls by instance type.
3. Use validated GameMaker runtime variable access to modify the relevant per-instance timer.
4. Use a narrowly scoped native patch if function interception is not practical.

Choose the least invasive and most stable option.

Do not globally hook these functions as a shortcut:

- QueryPerformanceCounter.
- GetTickCount.
- GetTickCount64.
- timeGetTime.
- Other global timing APIs.

That would recreate the same global Speedhack behaviour I am trying to avoid.

## ABI correctness

For every hook, establish:

- Exact function signature.
- Calling convention.
- Stack argument layout.
- Register usage.
- Return-value convention.
- Structure layout and alignment.
- Thread context.
- Original function behaviour.

Do not guess between __cdecl, __stdcall, __thiscall, or __fastcall.

Use the actual disassembly and calling code to determine the ABI.

The hook must call the original function when required and preserve expected behaviour.

## Address discovery

Never use blindly hardcoded absolute addresses.

Use:

- Executable fingerprinting.
- Module-relative RVAs.
- Verified byte signatures.
- Masked pattern scanning.
- Function-boundary validation.
- Expected call-site validation.
- Runtime sanity checks.

Each supported game build should have a separate verified profile.

For unknown builds:

- Detect the game.
- Collect information.
- Disable unsafe patching.
- Request further analysis rather than applying an unverified hook.

A signature that matches zero or multiple incompatible locations must fail safely.

## Runtime multiplier

Maintain the multiplier in thread-safe atomic state.

Provide safe runtime updates without restarting the game.

The native hook must not introduce excessive per-frame overhead.

Do not execute expensive scanning or logging operations inside high-frequency game hooks.

Use a small, efficient update path.

---

# 7. CRAFTING-SPECIFIC TIME SCALING

Implement acceleration according to the actual timer implementation discovered.

Examples of the mathematical transformations:

### Progress accumulation

If:

progress += delta;

Then the crafting-specific operation becomes conceptually:

progress += delta * multiplier;

### Countdown implementation

If:

remaining -= delta;

Then:

remaining = max(0, remaining - delta * multiplier);

### Duration-based implementation

If a job stores a fixed duration:

effective_duration = original_duration / multiplier;

### Timestamp-based implementation

If an individual station stores a completion deadline, adjust that station's deadline so that its remaining duration decreases at the configured multiplier.

Preserve monotonic behaviour and continuity.

These are implementation models, not assumptions about Forager's actual code.

Use whichever transformation correctly matches the verified production logic.

## Instant crafting

Instant crafting must be implemented safely.

Do not blindly write arbitrary items into the inventory.

Prefer invoking or allowing the original game's completion logic to execute exactly once.

Preserve:

- Resource consumption.
- Output generation.
- Queue progression.
- Completion events.
- Production bookkeeping.
- Save-state consistency.

Avoid:

- Duplicate products.
- Repeated completion callbacks.
- Negative resources.
- Broken queues.
- Infinite completion loops.

Do not bypass resource checks unless explicitly implemented as a separate feature.

---

# 8. BUILT-IN MEMORY SCANNER

Even though the main objective is automatic crafting acceleration, implement a useful memory scanner as a secondary debugging and discovery feature.

It should provide functionality similar to Cheat Engine's basic value scanner.

Use Windows APIs where appropriate:

- OpenProcess.
- CloseHandle.
- ReadProcessMemory.
- WriteProcessMemory.
- VirtualQueryEx.
- VirtualProtectEx.
- FlushInstructionCache.
- CreateToolhelp32Snapshot.
- Module32First.
- Module32Next.
- IsWow64Process2.

Implement:

### Scan modes

- Unknown initial value.
- Exact value.
- Increased value.
- Decreased value.
- Changed value.
- Unchanged value.
- Value between two limits.
- Value equal to previous scan.
- Value greater than previous scan.
- Value less than previous scan.

### Supported types

- Byte.
- 2-byte integer.
- 4-byte integer.
- 8-byte integer.
- Float.
- Double.
- Pointer-sized integer.

### Scanner design

- Scan committed readable memory regions.
- Ignore inaccessible and guard pages.
- Process large regions in chunks.
- Use aligned reads where appropriate.
- Avoid blocking the UI thread.
- Support cancellation.
- Report scan duration and candidate counts.
- Allow users to bookmark candidate addresses.
- Allow controlled candidate validation.

Read-only scanning should be the default.

Memory writes must require explicit user interaction or a verified backend operation.

A generic freeze function must not be mistaken for reliable crafting acceleration.

Raw addresses must not be treated as permanent across game restarts.

Use the scanner to discover candidate timer variables, then promote verified results into the appropriate game-version-specific implementation.

---

# 9. INJECTION AND PROCESS MANAGEMENT

The application must detect and attach to Forager safely.

Support:

- Automatic process discovery.
- Manual process selection.
- Launching Forager from the application.
- Attaching to an already-running instance.
- Detaching.
- Clean shutdown.
- Hook removal.

Investigate the safest compatible native DLL loading mechanism.

Possible approaches include:

- Official Forager mod-loading mechanisms, when sufficient.
- A launcher-controlled in-process DLL loader.
- A correctly implemented proxy DLL if technically necessary.

If using a version.dll proxy, correctly forward required exports to the real Windows system DLL.

Never overwrite an existing third-party version.dll without detecting and explaining the conflict.

The application must only operate on the selected Forager process.

Check target architecture before loading native components.

Verify that injection succeeded before reporting the application as attached.

---

# 10. APPLICATION ARCHITECTURE

Build a clean separation between the desktop interface and native code.

## Frontend

Use:

- C#.
- .NET 10 LTS.
- WPF.
- MVVM architecture.
- CommunityToolkit.Mvvm where helpful.

## Native component

Use:

- C++20.
- Windows SDK.
- MSVC.
- CMake.
- MinHook.
- Correct x86/x64 builds.

## IPC

Communicate between the WPF controller and injected native DLL using Windows Named Pipes.

Use a versioned message protocol.

Suggested commands:

- HELLO
- GET_STATUS
- GET_GAME_INFO
- SET_MULTIPLIER
- SET_CATEGORY_MULTIPLIER
- SET_INSTANT_MODE
- ENABLE_HOOK
- DISABLE_HOOK
- GET_HOOK_STATUS
- RESTORE
- SHUTDOWN

Messages should include:

- Protocol version.
- Process ID.
- Game fingerprint.
- Operation.
- Configuration values.
- Success/failure state.
- Error details.

Use length-prefixed or otherwise unambiguous message framing.

Do not allow malformed IPC messages to crash the injected DLL.

Use an appropriate local pipe security descriptor.

---

# 11. USER INTERFACE

Create a modern, polished Windows desktop application.

Visual direction:

- Dark theme.
- Professional typography.
- Minimalist layout.
- Subtle animations.
- Clear status indicators.
- No clutter.
- Responsive controls.

Main screen:

FORAGER CRAFTING ACCELERATOR

Game status:
- Not detected.
- Detected.
- Attached.
- Compatible.
- Unsupported build.

Game version:
[Automatically detected]

Process:
[Forager.exe]

Crafting speed:
[1×] [2×] [5×] [10×] [25×] [50×] [100×]

Custom multiplier:
[ Numeric input ]

[ Instant Crafting ]

Independent system controls:

- Workbench crafting: [ON/OFF]
- Forge and furnace: [ON/OFF]
- Industrial production: [ON/OFF]
- Automated production: [ON/OFF]
- Crafting queues: [ON/OFF]

Main controls:

[Attach to Forager]
[Detach]
[Apply Settings]
[Restore Original Behaviour]

Advanced section:

- Memory Scanner.
- Hook Information.
- Game Build Information.
- Debug Logging.
- Memory Watch List.
- Compatibility Report.

Display real application state, not decorative indicators.

A control must only indicate that a feature is active after the native component confirms it.

---

# 12. VERSION COMPATIBILITY SYSTEM

Game updates can change machine-code addresses.

Build a version-profile system.

Each profile should include:

- Game version.
- Executable architecture.
- Executable hash.
- .text section hash.
- Relevant module names.
- Function signatures.
- Expected instruction bytes.
- Relative addresses.
- Verified hook locations.
- Runtime version.
- Compatibility notes.

Store profiles in a structured JSON format.

Do not put arbitrary absolute memory addresses into the source code.

If a new Forager version appears:

1. Identify the changed executable.
2. Compare its fingerprint.
3. Re-run pattern discovery.
4. Validate candidate functions.
5. Confirm relevant behaviour.
6. Create a new profile only after validation.

Never automatically reuse an incompatible profile.

---

# 13. SAFETY AND RECOVERY

The application must be reversible.

Before any persistent game-file modification:

- Back up the original file.
- Save its SHA-256 hash.
- Store the original file path.
- Verify the backup.
- Generate the modified file separately.
- Validate the result before installation.

Prefer runtime-only modifications so the original game installation remains unchanged.

Do not touch save files unnecessarily.

Recommend testing with a copy of an existing save.

For native runtime hooks:

- Preserve original bytes or trampoline state.
- Track installed hooks.
- Remove hooks on clean detach.
- Restore modified data.
- Avoid unloading a DLL while game threads might still be executing its code.
- Handle game exit and unexpected process termination.
- Fail safely when validation fails.

Do not add persistence, unrelated process injection, anti-cheat bypasses, or system-wide modifications.

---

# 14. TESTING AND VALIDATION

Testing must establish that the actual crafting time changes.

Create a controlled test environment.

For every supported production system:

1. Record the time taken at 1×.
2. Repeat at 2×.
3. Repeat at 5×.
4. Repeat at 10×.
5. Repeat at 25×.
6. Repeat at 50×.
7. Repeat at 100×.
8. Test instant mode.

Use repeated trials and compare measured average production times.

For ordinary multipliers, target the expected scaling within a reasonable tolerance, accounting for frame timing and completion overhead.

Verify independently that:

- Player movement is unchanged.
- Combat speed is unchanged.
- Day/night cycles are unchanged.
- Animations are unchanged.
- Enemy behaviour is unchanged.
- Resources are consumed exactly once.
- Products are generated exactly once.
- Queues work.
- Multiple stations work simultaneously.
- Production continues after loading a save.
- The game behaves normally after detaching.

Measure native hook overhead.

Avoid continuous full-process memory scanning while gameplay is active.

Create unit tests for:

- Multiplier calculations.
- Timer transformations.
- IPC message serialization.
- Version fingerprinting.
- Signature validation.
- Backup and restoration.
- Invalid configuration handling.

Clearly distinguish between automated tests, simulations, and tests actually performed against Forager.

Never report a successful game test that has not been conducted.

---

# 15. PROJECT STRUCTURE

Use a clean modular solution.

Suggested layout:

ForagerCraftingAccelerator/
    
    ForagerCraftingAccelerator.sln
    
    src/
        Desktop/
            Views/
            ViewModels/
            Services/
            Models/
            Themes/

        Core/
            ProcessDiscovery/
            GameDetection/
            VersionProfiles/
            Configuration/
            IPC/
            Logging/

        Native/
            Injector/
            GameHook/
            MinHook/
            RuntimeAnalysis/
            MemoryScanner/
            SignatureScanner/
            TimerHooks/
            GameMakerRuntime/

    profiles/
        forager/

    tools/
        analysis/
        diagnostics/

    tests/
        Core.Tests/
        Native.Tests/
        Integration.Tests/

    docs/
        ARCHITECTURE.md
        REVERSE_ENGINEERING.md
        COMPATIBILITY.md
        TESTING.md

    scripts/
        build.ps1
        package.ps1

    README.md

Adjust the structure where technically justified.

Keep the native engine independent from the UI.

The desktop application must not contain game-specific memory offsets directly in its ViewModels or UI code.

---

# 16. DEVELOPMENT ROADMAP

Do not attempt to implement every feature simultaneously.

Work through these stages.

## Stage 0 — Environment inspection

Check for:

- Windows SDK.
- Visual Studio Build Tools.
- MSVC x86/x64 toolchains.
- CMake.
- .NET 10 SDK.
- Ghidra availability.
- The local Forager installation.

Generate an environment report.

## Stage 1 — Game reconnaissance

Inspect the actual Forager executable.

Determine its architecture, version, compilation method, and GameMaker runtime.

Inspect data.win using suitable tools.

Produce a reverse-engineering report.

Do not modify any files.

## Stage 2 — Crafting timer discovery

Identify at least one actual crafting-progress implementation.

Trace its execution and establish how its timer works.

Produce evidence supporting the identification.

Do not invent offsets or claim that a changing memory address is a verified timer.

## Stage 3 — First working prototype

Implement acceleration for one verified crafting system.

Start with 2× and 5×.

Prove that crafting becomes faster while unrelated game systems retain their original timing.

## Stage 4 — Complete native engine

Implement:

- Additional crafting categories.
- Runtime multiplier updates.
- Instant crafting.
- Version checks.
- Hook lifecycle management.
- Recovery.
- Logging.

## Stage 5 — Desktop application

Complete the WPF interface, IPC, configuration, and memory scanner.

## Stage 6 — Testing

Run builds, unit tests, and real game tests where the executable is available.

Fix all reproducible bugs.

## Stage 7 — Packaging

Provide a complete Windows build.

Include:

- Desktop executable.
- Required native DLLs.
- Configuration.
- Version profiles.
- README.
- Installation instructions.
- Uninstallation instructions.
- Recovery instructions.

---

# 17. STRICT ENGINEERING RULES

1. Do not make assumptions about unknown game variables.
2. Do not use arbitrary offsets found in old Cheat Engine tables.
3. Do not globally accelerate game time.
4. Do not implement a fake speed slider that has no connection to the actual game.
5. Do not claim that a hook works without verifying it.
6. Do not use Unity or Mono-specific APIs.
7. Do not assume GameMaker VM bytecode is editable in a YYC build.
8. Do not automatically patch an unsupported executable.
9. Do not modify save files.
10. Do not sacrifice game stability for a higher multiplier.
11. Do not write placeholder functions and describe them as completed.
12. Do not stop after generating the UI.
13. Build and test the actual native functionality.
14. Report every limitation honestly.
15. Prefer precise timer manipulation over increasing general game speed.

If the actual Forager executable is unavailable, build the reusable application infrastructure and analysis tools, then clearly identify which game-specific work still requires the executable.

If the game uses an unsupported compilation format or the actual timer cannot be identified, explain the blocker and provide the evidence collected.

Do not invent a successful implementation.

---

# FINAL DEFINITION OF DONE

The project is complete when I can:

1. Open Forager.
2. Launch Forager Crafting Accelerator.
3. Automatically detect and attach to my game.
4. Select 2×, 5×, 10×, 25×, 50×, or 100× crafting speed.
5. Enable instant crafting.
6. Change speeds while playing.
7. Accelerate crafting without accelerating player movement or the rest of the game's simulation.
8. Detach and return to normal gameplay.
9. Restart the game without corrupting anything.

The priority is a stable, genuine, Forager-specific crafting accelerator.

Build something that actually manipulates the game's crafting logic, rather than another generic Speedhack clone.