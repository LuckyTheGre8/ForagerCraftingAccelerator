# Changelog

## `0.9.0-rc1` — 2026-12-21

Complete infrastructure, desktop frontend, native `x86` hook engine, targeted injector, memory scanner, automated test suite, and packaging pipeline — ready for Phase 4 live-game timer verification.

### Added
- **Reconnaissance & RE (`docs/`):** Verified local `Forager.exe` is **32-bit x86 GameMaker Studio 2 YYC**; recorded exact SHA-256 hashes, PE table, `1,945` `gml_Object_*` and `2,244` `gml_Script_*` strings, `RValue` (`0x10`), `SStackTrace` (`0x0C`), and entry RVAs for `HandleCrafting`, `HandleBanks`, and `HandleQueue`.
- **Core Library (`.NET 10`):** Process discovery, `IsWow64Process2` arch detection, PE metadata & `.text` fingerprinting, strict JSON version profiles, verified backup/restore, compatibility report, `FCA1` IPC protocol & client, validated config store, structured logger, Models A–E scaling math, and full 7-type × 10-mode Memory Scanner with guarded writes and guided timer discovery.
- **Native Engine (`C++20` / `MSVC x86` / `MinHook v1.3.3`):** `ForagerHook.x86.dll`, `Injector.x86.exe`, `FcaDiag.x86.exe`, lock-free atomic runtime state, `InFlightGuard` unload drain barrier, `InstantCraftGuard`, masked unique signature scanner, CNG SHA-256 profile validator, and category hook controllers (Workbench, Forge/Furnace, Industrial, Automated, Queue).
- **Desktop App (WPF / MVVM):** Dark-theme main controls + collapsible **Advanced** diagnostics (Memory Scanner, Watch List, Hook Info, Build Info, Compatibility, Debug Log).
- **Tests:** `Core.Tests` (`37/37` passed), `Integration.Tests` (`1/1` simulated Named Pipe round-trip passed), `Native.Tests` (`4/4` suites passed via `ctest`).
- **Packaging:** `scripts/build.ps1` and `scripts/package.ps1` producing a portable archive with `SHA256SUMS.txt`.

### Known Limitations
- All hook entries in `profiles/forager/forager-v4.1.9-x86.json` are intentionally marked `verified: false` until dynamic timer verification is completed in Ghidra/x32dbg against a **test save copy**.
- Live in-game scaling benchmarks (`1×`–`100×` & Instant) have not yet been executed (no fabricated timings).
