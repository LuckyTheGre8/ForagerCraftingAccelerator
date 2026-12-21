# Forager Crafting Accelerator

A dedicated Windows desktop application (`.NET 10` WPF / MVVM) and native runtime engine (`C++20` / `MSVC x86` / `MinHook v1.3.3`) designed to accelerate **Forager** crafting and production timers **independently of global game time**.

> **Honest Current Status (`v0.9.0-rc1`):** Full application, IPC (`FCA1`), memory scanner, safe injector, version-profile engine, automated unit/native/simulated-integration tests, and packaging pipeline are built and passing (**0 warnings, 0 errors**). Live in-game crafting hooks in `profiles/forager/forager-v4.1.9-x86.json` are intentionally kept **`verified: false`** until Phase 4 dynamic timer verification is completed in Ghidra/x32dbg against a **test save copy**.

## Features Implemented
- Dark-theme WPF desktop frontend (`ForagerCraftingAccelerator.exe`) with zero hardcoded memory offsets.
- Automatic `Forager.exe` process discovery, `IsWow64Process2` architecture detection, PE metadata inspection, and SHA-256 fingerprinting.
- Strict JSON version profile system (`profiles/forager/schema.json`) that refuses unknown/mismatched builds.
- Speed presets (`1×`, `2×`, `5×`, `10×`, `25×`, `50×`, `100×`), custom multiplier validation, and safe single-fire Instant Crafting coordinator.
- Independent category controls: Workbench, Forge & Furnace, Industrial, Automated Structures, Crafting Queues.
- Matching-architecture targeted injector (`Injector.x86.exe`) + IPC `HELLO` handshake verification + ordered unload drain barrier (`ForagerHook.x86.dll`).
- Zero global timing API hooks (`QueryPerformanceCounter`, `GetTickCount*`, `timeGetTime`).
- Advanced diagnostics tabs: Memory Scanner (7 types, 10 modes, read-only default), Watch List, Hook Info, Game Build Info, Compatibility Report, Debug Log.

## Build & Test
```powershell
.\scripts\build.ps1 -Arch x86 -Configuration Release
```
Package release archive + `SHA256SUMS.txt`:
```powershell
.\scripts\package.ps1 -Arch x86 -Configuration Release -Version 0.9.0-rc1
```

## Install, Uninstall & Recovery
- **Install:** Extract the packaged archive to any folder. **No files are copied into your Forager directory.**
- **Save Safety:** Always back up `%LOCALAPPDATA%\Forager` and test using a **copy** of a save before live experiments.
- **Detach / Restore:** Click **Restore Original Behaviour** or **Detach** inside the app. Closing Forager resets everything automatically.
- **Uninstall:** Close the app and delete the extracted folder. Your Forager installation remains unmodified.

## Documentation
- [AGENTS.md](./AGENTS.md) · [DEVELOPMENT.md](./DEVELOPMENT.md) · [INSTRUCTIONS.md](./INSTRUCTIONS.md)
- [docs/ARCHITECTURE.md](./docs/ARCHITECTURE.md) · [docs/RECONNAISSANCE.md](./docs/RECONNAISSANCE.md) · [docs/REVERSE_ENGINEERING.md](./docs/REVERSE_ENGINEERING.md)
- [docs/TIMER_DISCOVERY.md](./docs/TIMER_DISCOVERY.md) · [docs/COMPATIBILITY.md](./docs/COMPATIBILITY.md) · [docs/TESTING.md](./docs/TESTING.md)
