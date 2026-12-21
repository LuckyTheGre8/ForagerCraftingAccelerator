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
