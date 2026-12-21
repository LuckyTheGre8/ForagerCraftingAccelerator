#pragma once

#include <cstdint>
#include <mutex>
#include <string>
#include <vector>

namespace fca::native {

struct ManagedHook {
    std::string id;
    std::string category;
    std::string timerModel;
    std::string signatureStatus;
    uintptr_t targetAddress = 0;
    uint32_t rva = 0;
    void* detour = nullptr;
    void* original = nullptr;
    bool enabled = false;
};

/// Owns MinHook initialization, hook registration, enable/disable, and clean rollback.
/// Never hooks global timing APIs (QPC, GetTickCount*, timeGetTime).
class HookManager {
public:
    HookManager() = default;
    ~HookManager();

    HookManager(const HookManager&) = delete;
    HookManager& operator=(const HookManager&) = delete;

    bool Initialize();
    void Shutdown();

    bool RegisterHook(
        const std::string& id,
        const std::string& category,
        const std::string& timerModel,
        uintptr_t targetAddress,
        uint32_t rva,
        void* detour,
        void** outOriginal);

    bool EnableHook(const std::string& id);
    bool DisableHook(const std::string& id);
    bool EnableAll();
    bool DisableAll();

    std::vector<ManagedHook> Snapshot() const;
    size_t InstalledCount() const;

private:
    mutable std::mutex mutex_;
    bool initialized_ = false;
    std::vector<ManagedHook> hooks_;
};

} // namespace fca::native
