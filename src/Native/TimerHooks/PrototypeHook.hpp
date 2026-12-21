#pragma once

#include "../GameHook/HookManager.hpp"
#include "../GameHook/RuntimeState.hpp"
#include "../RuntimeAnalysis/ModuleBounds.hpp"
#include <cstdint>
#include <string>

namespace fca::native {

struct HookDescriptor {
    std::string id;
    std::string category;
    std::string timerModel;
    uint32_t expectedRva = 0;
    std::string signature;
    std::string expectedPrologueBytes;
    bool requireExactRvaMatch = true;
    bool verified = false;
};

struct HookInstallReport {
    bool installed = false;
    std::string status; // "INSTALLED", "SKIPPED_UNVERIFIED", "SIG_NOT_FOUND", "SIG_AMBIGUOUS", "RVA_MISMATCH", "PROLOGUE_MISMATCH", "MH_FAILED"
    uintptr_t address = 0;
    uint32_t rva = 0;
};

/// Enforces INSTRUCTIONS.md §3 strict validation pipeline before any MinHook detour installs.
class PrototypeHookInstaller {
public:
    static HookInstallReport TryInstall(
        const ModulePeInfo& mainModule,
        HookManager& hookManager,
        const HookDescriptor& desc,
        void* detour,
        void** outOriginal);
};

} // namespace fca::native
