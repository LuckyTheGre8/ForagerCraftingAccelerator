#pragma once

#include "PrototypeHook.hpp"
#include "TimerScaling.hpp"
#include "../GameHook/RuntimeState.hpp"

namespace fca::native::categories {

/// Factory & Industrial production (objFactory, preserving objPowerPlant buffs).
/// Remains inert until its verified signature/RVA passes PrototypeHookInstaller::TryInstall.
inline HookDescriptor CreateIndustrialDescriptor(uint32_t expectedRva, const char* signature, const char* prologue, bool verified) {
    return HookDescriptor{
        "industrial_production",
        "Industrial",
        "ProgressAccumulation",
        expectedRva,
        signature ? signature : "",
        prologue ? prologue : "",
        true,
        verified
    };
}

inline double ApplyIndustrialStep(RuntimeState& state, double currentProgress, double delta, double targetProgress) noexcept {
    state.categories[static_cast<size_t>(CraftCategory::Industrial)].callCount.fetch_add(1, std::memory_order_relaxed);
    const double mult = state.GetEffectiveMultiplier(CraftCategory::Industrial);
    const bool instant = state.IsInstantActive(CraftCategory::Industrial);
    return TimerScaling::ScaleProgressIncrement(currentProgress, delta, mult, instant, targetProgress);
}

} // namespace fca::native::categories
