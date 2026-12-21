#pragma once

#include "PrototypeHook.hpp"
#include "TimerScaling.hpp"
#include "../GameHook/RuntimeState.hpp"

namespace fca::native::categories {

/// Queued crafting operations (HandleQueue / AddToQueue handoff).
/// Default Instant Mode policy: complete at most 1 queued item per game step
/// to prevent single-frame infinite loops or duplicated completion events.
inline HookDescriptor CreateQueueDescriptor(uint32_t expectedRva, const char* signature, const char* prologue, bool verified) {
    return HookDescriptor{
        "crafting_queue_handoff",
        "Queue",
        "QueueHandoff",
        expectedRva,
        signature ? signature : "",
        prologue ? prologue : "",
        true,
        verified
    };
}

inline double ApplyQueueCountdownStep(RuntimeState& state, double remaining, double delta) noexcept {
    state.categories[static_cast<size_t>(CraftCategory::Queue)].callCount.fetch_add(1, std::memory_order_relaxed);
    const double mult = state.GetEffectiveMultiplier(CraftCategory::Queue);
    const bool instant = state.IsInstantActive(CraftCategory::Queue);
    return TimerScaling::ScaleCountdown(remaining, delta, mult, instant);
}

} // namespace fca::native::categories
