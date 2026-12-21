#pragma once

#include <cstdint>

namespace fca::gm {

/// Forward declaration ONLY. Internal CInstance field offsets are NOT yet verified
/// in Ghidra for Forager v4.1.9 x86 and MUST NOT be invented here.
struct CInstance;

/// GMS2 YYC RValue layout verified statically from Forager.exe objdump disassembly
/// (docs/REVERSE_ENGINEERING.md §3.3):
///   - Total stride observed on stack: 0x10 (16 bytes)
///   - Value union at +0x00 (8 bytes)
///   - Flags at +0x08 (4 bytes — PENDING_GHIDRA_VERIFICATION)
///   - Kind at +0x0C (int32; 5 == VALUE_UNDEFINED observed in prologues)
struct RValue {
    union {
        double real;
        int64_t int64;
        int32_t int32;
        void* ptr;
    } value;
    uint32_t flags; // PENDING_GHIDRA_VERIFICATION
    int32_t kind;
};
static_assert(sizeof(RValue) == 0x10, "RValue size must match verified 16-byte stack stride.");
static_assert(offsetof(RValue, kind) == 0x0C, "RValue.kind must be at offset +0x0C.");

constexpr int32_t kValueUndefined = 5;

/// YYC call-stack node verified statically from HandleCrafting/HandleBanks/HandleQueue prologues
/// (docs/REVERSE_ENGINEERING.md §3.4).
#if defined(_M_IX86)
struct SStackTrace {
    SStackTrace* prev;
    const char* pName;
    int32_t line;
};
static_assert(sizeof(SStackTrace) == 0x0C, "SStackTrace must be 12 bytes on x86.");

/// Verified __cdecl YYC script entry signature observed on HandleCrafting/HandleBanks/HandleQueue.
/// Exact remaining args (argCount, args) remain PENDING_GHIDRA_VERIFICATION.
using YycScriptFn = RValue*(__cdecl*)(CInstance* self, CInstance* other, RValue* result, int argCount, RValue** args);
#endif

} // namespace fca::gm
