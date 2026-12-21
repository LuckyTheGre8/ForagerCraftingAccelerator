#pragma once

#include "PrototypeHook.hpp"
#include "TimerScaling.hpp"
#include "../GameHook/RuntimeState.hpp"

namespace fca::native::categories {

/// Workbench & general crafting stations (objCarpentryStation, objSewingStation, objCookpot, etc.).
/// Remains inert until its verified signature/RVA passes PrototypeHookInstaller::TryInstall.
inline HookDescriptor CreateWorkbenchDescriptor(uint32_t expectedRva, const char* signature, const char* prologue, bool verified) {
    return HookDescriptor{
        "workbench_crafting",
        "Workbench",
        "ProgressAccumulation",
        expectedRva,
        signature ? signature : "",
        prologue ? prologue : "",
        true,
        verified
    };
}

inline double ApplyWorkbenchStep(RuntimeState& state, double currentProgress, double delta, double targetProgress) noexcept {
    state.categories[static_cast<size_t>(CraftCategory::Workbench)].callCount.fetch_add(1, std::memory_order_relaxed);
    const double mult = state.GetEffectiveMultiplier(CraftCategory::Workbench);
    const bool instant = state.IsInstantActive(CraftCategory::Workbench);
    return TimerScaling::ScaleProgressIncrement(currentProgress, delta, mult, instant, targetProgress);
}

} // namespace fca::native::categories
