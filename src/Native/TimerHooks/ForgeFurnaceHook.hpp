#pragma once

#include "PrototypeHook.hpp"
#include "TimerScaling.hpp"
#include "../GameHook/RuntimeState.hpp"

namespace fca::native::categories {

/// Forge & Furnace production (objForge, objFurnace).
/// Remains inert until its verified signature/RVA passes PrototypeHookInstaller::TryInstall.
inline HookDescriptor CreateForgeFurnaceDescriptor(uint32_t expectedRva, const char* signature, const char* prologue, bool verified) {
    return HookDescriptor{
        "forge_furnace_production",
        "ForgeFurnace",
        "ProgressAccumulation",
        expectedRva,
        signature ? signature : "",
        prologue ? prologue : "",
        true,
        verified
    };
}

inline double ApplyForgeFurnaceStep(RuntimeState& state, double currentProgress, double delta, double targetProgress) noexcept {
    state.categories[static_cast<size_t>(CraftCategory::ForgeFurnace)].callCount.fetch_add(1, std::memory_order_relaxed);
    const double mult = state.GetEffectiveMultiplier(CraftCategory::ForgeFurnace);
    const bool instant = state.IsInstantActive(CraftCategory::ForgeFurnace);
    return TimerScaling::ScaleProgressIncrement(currentProgress, delta, mult, instant, targetProgress);
}

} // namespace fca::native::categories
