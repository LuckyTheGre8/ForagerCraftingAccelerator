# Game Reconnaissance Report

> Read-only inspection of the local Forager installation. No game files or save files were modified.

## 1. Executable Location & Version Info (Step 1.1)

| Field | Value |
|---|---|
| Executable Path | `F:\lucky\Forager-Steamrip.com\Forager v4.1.9\Forager.exe` |
| File Size | `25,558,016` bytes (~24.37 MiB) |
| Last Write Time (UTC) | `2021-01-30T06:04:40.0000000Z` |
| File Version (PE resource) | `3.0.0.0` |
| Product Version (PE resource) | `3.0.0.0` |
| Product Name | `Forager` |
| Company Name | `HopFrog` |
| Folder Label / Reported Game Version | `Forager v4.1.9` (from folder name; PE resource stays `3.0.0.0`) |
| File Description / Internal / Original Name | *(empty in PE version resource)* |

## 2. PE Headers & Section Table (Step 1.2)

| Field | Value |
|---|---|
| DOS Magic | `0x5A4D` (`MZ`) |
| PE Signature | `0x00004550` (`PE\0\0`) |
| Machine | `0x014C` (**x86 / 32-bit**) |
| Optional Header Magic | `0x010B` (**PE32**) |
| PE TimeDateStamp | `0x60148428` (`2021-01-29T21:54:48.0000000Z`) |
| Number of Sections | `7` |
| SizeOfImage | `0x01AC1000` (`28,053,504` bytes) |
| Subsystem | `2` (`IMAGE_SUBSYSTEM_WINDOWS_GUI`) |

### Section Table

| # | Name | VirtualAddress | VirtualSize | RawPtr | RawSize | Characteristics |
|---:|---|---:|---:|---:|---:|---:|
| 0 | `.text` | `0x00001000` | `0x0153BD99` | `0x00000400` | `0x0153BE00` | `0x60000020` |
| 1 | `.rdata` | `0x0153D000` | `0x00141BBC` | `0x0153C200` | `0x00141C00` | `0x40000040` |
| 2 | `.data` | `0x0167F000` | `0x00350058` | `0x0167DE00` | `0x000F3E00` | `0xC0000040` |
| 3 | `.mydata` | `0x019D0000` | `0x00000008` | `0x01771C00` | `0x00000200` | `0xD0000040` |
| 4 | `_RDATA` | `0x019D1000` | `0x00022110` | `0x01771E00` | `0x00022200` | `0x40000040` |
| 5 | `.rsrc` | `0x019F4000` | `0x000461A0` | `0x01794000` | `0x00046200` | `0x40000040` |
| 6 | `.reloc` | `0x01A3B000` | `0x000859BC` | `0x017DA200` | `0x00085A00` | `0x42000040` |

## 3. SHA-256 Fingerprints (Step 1.3)

Both hashes were computed twice independently and matched identically:

| Target | Length (bytes) | SHA-256 (lowercase hex) |
|---|---:|---|
| `Forager.exe` | `25,558,016` | `ad2b90f164320f646c340b0be60af966851dfdc74dce366580f3dcd531853ae6` |
| `.text` section (`min(VSize, RawSize)` from disk `RawPtr=0x00000400`) | `22,265,241` | `6577acfdd3c75487d680f4eceb8b4ac3f3276f8c172d57fdd984e4a7f4a9b620` |

## 4. `data.win` Inspection (Step 1.4)

| Field | Value |
|---|---|
| Present | **YES** (`F:\lucky\Forager-Steamrip.com\Forager v4.1.9\data.win`) |
| Size | `107,006,660` bytes (~102.05 MiB) |
| SHA-256 | `0f5ccbfbbd80dd7eb5f1c4fde676c4c1f8f1dc77e24bcce9086d8ec2b38144e8` |
| IFF Header | `FORM`, `FormSize = 107,006,652` (`FormSize + 8 == 107,006,660`) |
| `GEN8` Chunk | `Offset = 0x00000008`, `Size = 304`, `IsDebugDisabled = 1`, `BytecodeVersion = 17` |

### Notable Chunks Present (and Absent)
- **Present:** `GEN8`, `OPTN`, `LANG`, `EXTN`, `SOND`, `AGRP`, `SPRT`, `BGND`, `PATH`, `SCPT`, `GLOB`, `SHDR`, `FONT`, `TMLN`, `OBJT`, `ROOM`, `DAFL`, `EMBI`, `TPAG`, `TGIN`, `STRG`, `TXTR`, `AUDO`.
- **Absent:** `CODE`, `VARI`, `FUNC` — confirming compiled GML bytecode is **not** stored in `data.win`.

## 5. GameMaker Runtime & Compilation Model (Step 1.5)

- **Compilation Model:** **CONFIRMED GameMaker YYC (native compiled C++ / x86 machine code)**
- **Supporting Evidence:**
  1. `data.win` contains **no** `CODE`, `VARI`, or `FUNC` chunks (`BytecodeVersion = 17` = GameMaker Studio 2).
  2. `Forager.exe` `.text` section is **22.26 MiB** (`22,265,241` bytes), holding the compiled GML game logic alongside the runner.
  3. `options.ini` contains `[LLVM-WINDOWS]` pointing to `VisualStudioDir=C:\Program Files (x86)\Microsoft Visual Studio\2019\Community\VC\Auxiliary\Build/vcvars32.bat` (32-bit MSVC YYC build).
  4. `Forager.exe` `.rdata` retains **1,945 `gml_Object_*` ASCII strings** and **2,244 `gml_Script_*` ASCII strings** (major reverse-engineering lead for Phase 3).
  5. Sample retained event names: `gml_Object_objEmpty_PreCreate_0`, `gml_Object_InitController_Create_0`, `gml_Object_Data_Create_0`, `gml_Object_Data_Other_10`–`15`.
- **Implication:** UndertaleModTool cannot edit the compiled native GML logic in this executable. Native reverse engineering + MinHook (or official Mod API evaluation in Phase 2) is required.

## 6. Bundled Modules, Third-Party DLLs & Existing Mods (Step 1.6)

Game directory contents (`F:\lucky\Forager-Steamrip.com\Forager v4.1.9\`):

| Entry | Type | Size (bytes) | Notes |
|---|---|---:|---|
| `Forager.exe` | Executable | `25,558,016` | Main game binary (x86 YYC) |
| `data.win` | Data file | `107,006,660` | GMS2 YYC assets/metadata |
| `audiogroup1.dat` | Audio data | `25,139,091` | Game audio bank |
| `catch_error.dll` | Bundled DLL | `336,896` | GameMaker extension (`[catch_error]`) |
| `Imguigml.dll` | Bundled DLL | `744,448` | GameMaker extension (`[extImguiGML]`) |
| `rousrDissonance.dll` | Bundled DLL | `87,040` | Discord RPC extension (`[extRousrDissonance]`) |
| `steam_api.dll` | Bundled DLL | `863,744` | Steamworks API DLL (32-bit) |
| `data.txt`, `options.ini`, `valve.ini`, `Icon.ico` | Config/assets | — | Standard distribution files |
| `local/`, `Profile/` | Directories | — | Distribution subdirectories |
| `unins000.exe`, `unins000.dat` | Uninstaller | — | Installer metadata |

- **Existing `version.dll` proxy conflict:** **NONE** (no `version.dll` present in game folder).
- **Existing `mods/` directory:** **NOT PRESENT** (no installed mods detected).
- **Live loaded modules:** `Forager.exe` was no longer running during Step 1.6 inspection, so runtime non-system module enumeration will be re-checked during Phase 4 dynamic investigation.

## 7. Target Architecture Decision & Final Summary (Step 1.7)

- **Target Executable Architecture:** **x86 (32-bit, PE32, `Machine = 0x014C`)**
- **Mandatory Native Build Rule:**
  - `ForagerHook.x86.dll` **MUST** be compiled for **x86 (32-bit)**.
  - `Injector.x86.exe` **MUST** be compiled for **x86 (32-bit)** (to prevent cross-bitness `LoadLibraryW` crashes from an x64 host).
  - Do **not** inject an x64 DLL into this `Forager.exe` process.
- **Desktop Frontend (`src/Desktop/`):** Can remain `win-x64` (or `AnyCPU`), dispatching strictly to `Injector.x86.exe` after `IsWow64Process2` confirms `X86`.
- **Save File Safety:** Zero game files or save files were modified during Phase 1.
- **Primary Next Lead (Phase 2 & 3):**
  1. Evaluate whether Forager's official Mod API (`[Forager_Scripting]` present in `options.ini`) can read/modify crafting timers cleanly before committing solely to native YYC hooks.
  2. In parallel/fallback, use the `1,945` `gml_Object_*` and `2,244` `gml_Script_*` strings retained in `.rdata` to map crafting/production native routines in Ghidra (Phase 3).
