#include "HookManager.hpp"
#include "../RuntimeAnalysis/NativeLogger.hpp"

#include <MinHook.h>

namespace fca::native {

HookManager::~HookManager() {
    Shutdown();
}

bool HookManager::Initialize() {
    std::lock_guard<std::mutex> lock(mutex_);
    if (initialized_) {
        return true;
    }

    MH_STATUS status = MH_Initialize();
    if (status != MH_OK && status != MH_ERROR_ALREADY_INITIALIZED) {
        NativeLogger::Instance().Error("HookManager", "MH_Initialize failed.");
        return false;
    }

    initialized_ = true;
    return true;
}

void HookManager::Shutdown() {
    std::lock_guard<std::mutex> lock(mutex_);
    if (!initialized_) {
        return;
    }

    MH_DisableHook(MH_ALL_HOOKS);
    for (auto& hook : hooks_) {
        if (hook.targetAddress != 0) {
            MH_RemoveHook(reinterpret_cast<LPVOID>(hook.targetAddress));
        }
        hook.enabled = false;
    }
    hooks_.clear();

    MH_Uninitialize();
    initialized_ = false;
}

bool HookManager::RegisterHook(
    const std::string& id,
    const std::string& category,
    const std::string& timerModel,
    uintptr_t targetAddress,
    uint32_t rva,
    void* detour,
    void** outOriginal) {

    if (!targetAddress || !detour || !outOriginal) {
        return false;
    }

    std::lock_guard<std::mutex> lock(mutex_);
    if (!initialized_) {
        return false;
    }

    for (const auto& existing : hooks_) {
        if (existing.id == id || existing.targetAddress == targetAddress) {
            return false;
        }
    }

    void* orig = nullptr;
    MH_STATUS status = MH_CreateHook(reinterpret_cast<LPVOID>(targetAddress), detour, &orig);
    if (status != MH_OK) {
        NativeLogger::Instance().Error("HookManager", ("MH_CreateHook failed for " + id).c_str());
        return false;
    }

    *outOriginal = orig;
    hooks_.push_back(ManagedHook{
        id,
        category,
        timerModel,
        "UNIQUE_MATCH",
        targetAddress,
        rva,
        detour,
        orig,
        false
    });
    return true;
}

bool HookManager::EnableHook(const std::string& id) {
    std::lock_guard<std::mutex> lock(mutex_);
    for (auto& hook : hooks_) {
        if (hook.id == id) {
            if (hook.enabled) return true;
            if (MH_EnableHook(reinterpret_cast<LPVOID>(hook.targetAddress)) == MH_OK) {
                hook.enabled = true;
                return true;
            }
            return false;
        }
    }
    return false;
}

bool HookManager::DisableHook(const std::string& id) {
    std::lock_guard<std::mutex> lock(mutex_);
    for (auto& hook : hooks_) {
        if (hook.id == id) {
            if (!hook.enabled) return true;
            if (MH_DisableHook(reinterpret_cast<LPVOID>(hook.targetAddress)) == MH_OK) {
                hook.enabled = false;
                return true;
            }
            return false;
        }
    }
    return false;
}

bool HookManager::EnableAll() {
    std::lock_guard<std::mutex> lock(mutex_);
    if (!initialized_) return false;
    if (hooks_.empty()) return true;
    if (MH_EnableHook(MH_ALL_HOOKS) != MH_OK) return false;
    for (auto& hook : hooks_) {
        hook.enabled = true;
    }
    return true;
}

bool HookManager::DisableAll() {
    std::lock_guard<std::mutex> lock(mutex_);
    if (!initialized_) return true;
    if (hooks_.empty()) return true;
    if (MH_DisableHook(MH_ALL_HOOKS) != MH_OK) return false;
    for (auto& hook : hooks_) {
        hook.enabled = false;
    }
    return true;
}

std::vector<ManagedHook> HookManager::Snapshot() const {
    std::lock_guard<std::mutex> lock(mutex_);
    return hooks_;
}

size_t HookManager::InstalledCount() const {
    std::lock_guard<std::mutex> lock(mutex_);
    return hooks_.size();
}

} // namespace fca::native
