# Reverse Engineering Notes & Database

> Target Build: `Forager.exe` (`x86` PE32, `ImageBase = 0x00400000`, `SHA-256 = ad2b90f164320f646c340b0be60af966851dfdc74dce366580f3dcd531853ae6`).
> Rule: No invented symbols, offsets, signatures, or unverified addresses. All unverified details are marked `PENDING_GHIDRA_VERIFICATION`.

## 1. Reverse-Engineering Database Schema (Step 3.1)

Every entry added to this database uses the following structured fields:

| Field | Description |
|---|---|
| `Name / Purpose` | Original GML/YYC symbol name (if retained in `.rdata`) or descriptive purpose |
| `RVA` | Module-relative address (`VA - ImageBase`), hex `0xXXXXXXXX` (never absolute runtime VA) |
| `Function Signature` | Verified C/C++ prototype |
| `Calling Convention` | Proven ABI (`__cdecl`, `__stdcall`, `__thiscall`, `__fastcall`) from caller + callee `ret` |
| `Arguments` | Ordered argument list, types, and stack/register locations |
| `Return Type` | Return type and register/stack convention |
| `Related Structures` | Structs accessed (e.g., `RValue`, `CInstance`, `SStackTrace`) |
| `Cross-References` | `.text` / `.rdata` RVAs referencing the string or function |
| `Confidence Level` | `LOW` · `MEDIUM` · `HIGH` · `VERIFIED` |
| `Validation Status` | `STATIC_ONLY` · `PENDING_GHIDRA_VERIFICATION` · `DYNAMIC_VERIFIED` · `HOOK_VERIFIED` |

## 2. GML Event & Script String Reference Catalog (Step 3.2)

Scanned `.rdata` (`RVA = 0x0153D000`, `RawPtr = 0x0153C200`, `RawSize = 0x00141C00`):

| Category | Total Matches |
|---|---:|
| `gml_Object_*` (all events) | `1,945` |
| `gml_Object_*_Create_0` | `312` |
| `gml_Object_*_Step_0` | `210` |
| `gml_Object_*_Alarm_0` | `73` |
| `gml_Script_*` | `2,244` |
| Crafting/production keyword-filtered `gml_Object_*` (unique) | `142` |
| Crafting/production keyword-filtered `gml_Script_*` (unique) | `54` |

### Verified Key Script String Xrefs (`.text` `imm32` scan, each unique = 1 hit)

| String Name | String RVA | `.text` Xref RVA | Notes |
|---|---:|---:|---|
| `gml_Script_HandleCrafting` | `0x0153DB70` | `0x000AB7C0` | Unique hit inside YYC stack-frame init |
| `gml_Script_HandleFishTraps` | `0x0153DBC7` | `0x000B198F` | Unique hit inside YYC stack-frame init |
| `gml_Script_HandleBanks` | `0x0153DC14` | `0x000B332F` | Unique hit inside YYC stack-frame init |
| `gml_Script_HandleMiners` | `0x0153DCB6` | `0x000B5DA0` | Unique hit inside YYC stack-frame init |
| `gml_Script_HandleMiningRods` | `0x0153DF18` | `0x000B81D0` | Unique hit inside YYC stack-frame init |
| `gml_Script_HandleBallistas` | `0x0153DFAC` | `0x000BAFCF` | Unique hit inside YYC stack-frame init |
| `gml_Script_ItemIsBeingCrafted` | `0x01547CB8` | `0x002BE1FC` | Unique hit inside YYC stack-frame init |
| `gml_Script_HandleQueue` | `0x0154BDBF` | `0x004279DF` | Unique hit inside YYC stack-frame init |
| `gml_Script_AddToQueue` | `0x0154BDF4` | `0x004288A9` | Unique hit inside YYC stack-frame init |

## 3. `RValue` Structure Layout (Step 3.3)

Observed directly in `objdump` disassembly of `HandleCrafting` (`VA 0x004AB7E7–0x004AB804`), `HandleBanks` (`VA 0x004B3356–0x004B3373`), and `HandleQueue` (`VA 0x00827A06–0x00827A23`):

```text
mov DWORD PTR [esp+0x624], 0x5   ; RValue[0].kind = 5 (VALUE_UNDEFINED)
mov DWORD PTR [esp+0x618], 0x0   ; RValue[0].value (low/ptr) = 0
mov DWORD PTR [esp+0x614], 0x5   ; RValue[1].kind = 5 (stride = 0x10 bytes)
```

| Offset | Size | Field | Status | Confidence |
|---:|---:|---|---|---|
| `+0x00` | 8 | Value union (e.g., `double` / `int64` / `ptr` in low dword) | `STATIC_ONLY` (`[esp+0x618] = 0`) | `HIGH` |
| `+0x08` | 4 | Flags (suspected GMS2 `uint32 flags`) | `PENDING_GHIDRA_VERIFICATION` | `LOW` |
| `+0x0C` | 4 | `kind` (`int32`, `0x5` = `VALUE_UNDEFINED`) | `STATIC_ONLY` (`[esp+0x624] = 5`) | `HIGH` |
| **Total** | **16 (`0x10`)** | Observed stack slot stride (`0x624 - 0x614 = 0x10`) | `STATIC_ONLY` | `HIGH` |

## 4. `SStackTrace`, `CInstance` & Variable Tables (Step 3.4)

### 4.1 Verified YYC Call-Stack Node (`SStackTrace`)

Observed in `HandleCrafting`, `HandleBanks`, and `HandleQueue` prologues:
- Global head pointer: `VA 0x01B77490` (`RVA 0x01777490`).

| Offset | Size | Field | Status | Confidence |
|---:|---:|---|---|---|
| `+0x00` | 4 | `prev` (`SStackTrace*`) | `STATIC_ONLY` | `HIGH` |
| `+0x04` | 4 | `pName` (`const char*`, e.g., `"gml_Script_HandleCrafting"`) | `STATIC_ONLY` | `HIGH` |
| `+0x08` | 4 | `line` (`int32`, initialized to `0`) | `STATIC_ONLY` | `HIGH` |
| **Total** | **12 (`0x0C`)** | Linked-list frame pushed on function entry | `STATIC_ONLY` | `HIGH` |

### 4.2 `CInstance` & Variable Tables

- `CInstance* self` is confirmed passed at `[ebp+0x08]`; `CInstance* other` at `[ebp+0x0C]`.
- Exact internal offsets of `CInstance` (e.g., `i_id`, `i_object_index`, `i_yyvarsMap`, built-in variable array) are **`PENDING_GHIDRA_VERIFICATION`**. No offsets are assumed here.

## 5. Runtime Variable Getter & Setter Routines (Step 3.5)

- **Targets:** `Variable_GetValue` / `Variable_SetValue` (or GMS2 YYC equivalents such as `YYGML_Variable_GetValue` / `Variable_GetValue_Direct` / hash-map lookups).
- **Status:** **`PENDING_GHIDRA_VERIFICATION`** (Ghidra and x32dbg are not yet installed in this environment).
- **Next Verification Action:** Load `Forager.exe` in Ghidra (x86:LE:32:default, MSVC), open `HandleCrafting` (`RVA 0x000AB790`) and `HandleQueue` (`RVA 0x004279C0`), and trace the `call` targets that read/write `RValue` slots using `self` (`[ebp+0x08]`). Confirm exact ABI from both callee `ret` and caller stack cleanup.

## 6. Instance Lookup & Event Dispatch Paths (Step 3.6)

### 6.1 Verified YYC Script Entry Convention

Observed across `HandleCrafting` (`RVA 0x000AB790`), `HandleBanks` (`RVA 0x000B3310`), and `HandleQueue` (`RVA 0x004279C0`):
- Preceding functions terminate with plain **`ret` (`0xC3`)** — consistent with **`__cdecl`**.
- Prologue pattern:
  - `push ebp; mov ebp, esp; push ebx; push edi; push esi; and esp, 0xfffffff8 (or -16); sub esp, <frame>`
- Observed stack arguments:
  - `[ebp+0x08]` → `CInstance* self`
  - `[ebp+0x0C]` → `CInstance* other`
  - `[ebp+0x10]` → `RValue* result`
  - Remaining args (`int argCount`, `RValue** args`) → `PENDING_GHIDRA_VERIFICATION`

### 6.2 Instance Lookup & Object Dispatch Tables

- **Status:** **`PENDING_GHIDRA_VERIFICATION`**
- **Next Verification Action:** In Ghidra, locate callers of `gml_Object_objForge_Step_0`, `gml_Object_objFurnace_Step_0`, `gml_Object_objFactory_Step_0`, and `gml_Script_HandleCrafting` to map object-to-event dispatch tables and confirm whether `HandleCrafting` is a shared function across all crafting stations.

## 7. Shortlisted Crafting & Production Event Functions (Step 3.7)

### 7.1 High-Priority Script Candidates (with verified entry RVAs where extracted)

| Category | Symbol | String RVA | Entry RVA | Confidence | Status |
|---|---|---:|---:|---|---|
| Shared Crafting | `gml_Script_HandleCrafting` | `0x0153DB70` | `0x000AB790` | `HIGH` | `STATIC_ONLY` / `PENDING_GHIDRA_VERIFICATION` |
| Queue Progression | `gml_Script_HandleQueue` | `0x0154BDBF` | `0x004279C0` | `HIGH` | `STATIC_ONLY` / `PENDING_GHIDRA_VERIFICATION` |
| Queue Enqueue | `gml_Script_AddToQueue` | `0x0154BDF4` | *(xref `0x004288A9`)* | `MEDIUM` | `STATIC_ONLY` / `PENDING_GHIDRA_VERIFICATION` |
| Crafting State | `gml_Script_ItemIsBeingCrafted` | `0x01547CB8` | *(xref `0x002BE1FC`)* | `MEDIUM` | `STATIC_ONLY` / `PENDING_GHIDRA_VERIFICATION` |
| Automated — Bank | `gml_Script_HandleBanks` | `0x0153DC14` | `0x000B3310` | `HIGH` | `STATIC_ONLY` / `PENDING_GHIDRA_VERIFICATION` |
| Automated — Fish Trap | `gml_Script_HandleFishTraps` | `0x0153DBC7` | *(xref `0x000B198F`)* | `MEDIUM` | `STATIC_ONLY` / `PENDING_GHIDRA_VERIFICATION` |
| Automated — Miner | `gml_Script_HandleMiners` | `0x0153DCB6` | *(xref `0x000B5DA0`)* | `MEDIUM` | `STATIC_ONLY` / `PENDING_GHIDRA_VERIFICATION` |
| Automated — Mining Rod | `gml_Script_HandleMiningRods` | `0x0153DF18` | *(xref `0x000B81D0`)* | `MEDIUM` | `STATIC_ONLY` / `PENDING_GHIDRA_VERIFICATION` |
| Automated — Ballista | `gml_Script_HandleBallistas` | `0x0153DFAC` | *(xref `0x000BAFCF`)* | `MEDIUM` | `STATIC_ONLY` / `PENDING_GHIDRA_VERIFICATION` |

### 7.2 High-Priority Object Event String Candidates (`.rdata` RVAs)

| Category | Object | `Create_0` RVA | `Step_0` RVA | `Alarm_0` RVA |
|---|---|---:|---:|---:|
| Forge & Furnace | `objForge` | `0x0155BFDF` | `0x0155C008` | — |
| Forge & Furnace | `objFurnace` | `0x0155BEDC` | `0x0155BF38` | — |
| Industrial | `objFactory` | `0x0155D51E` | `0x0155D5C0` | — |
| Industrial | `objPowerPlant` | `0x0155D3E7` | `0x0155D418` | — |
| Workbench / Stations | `objCarpentryStation` | `0x0155DEAF` | `0x0155DEE0` | — |
| Workbench / Stations | `objSewingStation` | `0x0155C089` | `0x0155C0B8` | — |
| Workbench / Stations | `objCookpot` | `0x0155C2BF` | `0x0155C2E8` | — |
| Workbench / Stations | `objCauldron` | `0x0155CEE7` | — | — |
| Workbench / Stations | `objInscriptionTable` | `0x0155CF7F` | — | — |
| Automated Structures | `objBank` | `0x0155D1E6` | `0x0155D324` | `0x0155D274` |
| Automated Structures | `objFishTrap` | `0x0155C159` | `0x0155C188` | — |
| Automated Structures | `objMiningRod` | `0x0155C8F6` | `0x0155C93F` | *(Alarm_1: `0x0159B5D5`)* |
| Automated Structures | `objBallista` | `0x0155CC31` | `0x0155CC60` | `0x0159B5F5` |
| Automated Structures | `objQuarry` | `0x0155DC5B` | `0x0155DD00` | — |
| Automated Structures | `objDroid` | `0x015592D8` | — | `0x0159B518` |

> **Honesty Note:** None of these functions are approved for hooking yet. Phase 4 must trace their actual timer update logic, confirm which ones are shared vs isolated, and verify exact completion semantics before writing any hook code.
