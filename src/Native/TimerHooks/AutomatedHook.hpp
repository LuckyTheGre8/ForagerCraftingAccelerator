#pragma once

#include "PrototypeHook.hpp"
#include "TimerScaling.hpp"
#include "../GameHook/RuntimeState.hpp"

namespace fca::native::categories {

/// Automated production structures (objBank, objFishTrap, objMiningRod, objBallista, objQuarry).
/// Supports both elapsed-time and integer GameMaker Alarm models (via FrameAlarmAccumulator).
inline HookDescriptor CreateAutomatedDescriptor(
    const char* id,
    uint32_t expectedRva,
    const char* signature,
    const char* prologue,
    const char* timerModel,
    bool verified) {
    return HookDescriptor{
        id ? id : "automated_production",
        "Automated",
        timerModel ? timerModel : "FrameAlarm",
        expectedRva,
        signature ? signature : "",
        prologue ? prologue : "",
        true,
        verified
    };
}

inline int ApplyAutomatedAlarmTick(
    RuntimeState& state,
    TimerScaling::FrameAlarmAccumulator& accumulator,
    int currentAlarm) noexcept {
    state.categories[static_cast<size_t>(CraftCategory::Automated)].callCount.fetch_add(1, std::memory_order_relaxed);
    const double mult = state.GetEffectiveMultiplier(CraftCategory::Automated);
    const bool instant = state.IsInstantActive(CraftCategory::Automated);
    return accumulator.ConsumeTicks(currentAlarm, mult, instant);
}

} // namespace fca::native::categories
