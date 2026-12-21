# Version Compatibility Guide

## 1. Analyzed Build Reference

| Build | Architecture | `Forager.exe` SHA-256 | `.text` SHA-256 | `data.win` SHA-256 | Hooks Verified |
|---|---|---|---|---|---|
| `v4.1.9` (PE `3.0.0.0`, GMS2 YYC) | **x86 (32-bit)** | `ad2b90f164320f646c340b0be60af966851dfdc74dce366580f3dcd531853ae6` | `6577acfdd3c75487d680f4eceb8b4ac3f3276f8c172d57fdd984e4a7f4a9b620` | `0f5ccbfbbd80dd7eb5f1c4fde676c4c1f8f1dc77e24bcce9086d8ec2b38144e8` | **No** (`verified: false` — pending Phase 4 dynamic verification) |

## 2. Build Identification Rules
A version profile is selected **only** when **all** match:
- Target executable architecture (`x86` or `x64`) matches DLL/injector build.
- `Forager.exe` disk SHA-256 matches `hashes.exeSha256`.
- `.text` section (`min(VirtualSize, SizeOfRawData)` on disk) SHA-256 matches `hashes.textSha256`.
- If specified, `data.win` SHA-256 matches `hashes.dataWinSha256`.
- Each enabled hook signature matches **exactly 1** location in `.text` and passes prologue/RVA checks.

## 3. Unknown or Unsupported Builds Policy
- Status is honestly reported as `UnsupportedBuild`.
- **Zero** native hooks or patches are installed.
- The **read-only Guided Memory-Discovery** scanner remains available.

## 4. Third-Party DLL & Mod Conflicts
- If an existing third-party `version.dll` is detected in Forager's folder, `GameModuleInspector` and `ProxyConflictGuard` flag the conflict and refuse to overwrite it.
- Default injection uses launcher-controlled `Injector.x86.exe` → `ForagerHook.x86.dll` (zero files written to the game directory).

## 5. Adding a New Game Version Profile
1. Inspect the new executable read-only (architecture, PE info, SHA-256 hashes).
2. Run dynamic timer discovery on a **dedicated test save copy**.
3. Verify exact timer update RVAs, calling conventions, and masked byte signatures in Ghidra/x32dbg.
4. Add a new JSON file under `profiles/forager/` conforming to `profiles/forager/schema.json`.
5. Mark individual hooks `verified: true` **only after** live-game repeated-trial validation passes.
