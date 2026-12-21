#pragma once

#include "../GameHook/RuntimeState.hpp"
#include <algorithm>
#include <cmath>

namespace fca::native {

/// Pure crafting-specific time scaling helpers matching INSTRUCTIONS.md §2.2 (Models A–E).
/// Zero global timer hooking; applied strictly inside verified crafting detours.
namespace TimerScaling {

inline double ScaleProgressIncrement(double currentProgress, double delta, double multiplier, bool instantMode, double targetProgress) noexcept {
    if (instantMode) {
        return (std::max)(currentProgress, targetProgress);
    }
    const double m = RuntimeState::SanitizeMultiplier(multiplier);
    const double safeDelta = (std::isfinite(delta) && delta > 0.0) ? delta : 0.0;
    return currentProgress + (safeDelta * m);
}

inline double ScaleCountdown(double remaining, double delta, double multiplier, bool instantMode) noexcept {
    if (instantMode || remaining <= 0.0) {
        return 0.0;
    }
    const double m = RuntimeState::SanitizeMultiplier(multiplier);
    const double safeDelta = (std::isfinite(delta) && delta > 0.0) ? delta : 0.0;
    return (std::max)(0.0, remaining - (safeDelta * m));
}

inline double ScaleJobDuration(double originalDuration, double multiplier, bool instantMode, double minSafeDuration = 0.0) noexcept {
    if (!std::isfinite(originalDuration) || originalDuration <= 0.0 || instantMode) {
        return (std::max)(0.0, minSafeDuration);
    }
    const double m = RuntimeState::SanitizeMultiplier(multiplier);
    return (std::max)(minSafeDuration, originalDuration / m);
}

inline double ScaleDeadlineMonotonic(double deadline, double now, double delta, double multiplier, bool instantMode) noexcept {
    if (instantMode || deadline <= now) {
        return now;
    }
    const double m = RuntimeState::SanitizeMultiplier(multiplier);
    const double safeDelta = (std::isfinite(delta) && delta > 0.0) ? delta : 0.0;
    const double remaining = deadline - now;
    const double extraAdvance = safeDelta * (m - 1.0);
    return deadline - (std::min)(remaining, extraAdvance);
}

/// Model E: Fractional accumulator for integer frame counters / GameMaker alarms.
class FrameAlarmAccumulator {
public:
    int ConsumeTicks(int currentAlarm, double multiplier, bool instantMode) noexcept {
        if (currentAlarm <= 0) {
            carry_ = 0.0;
            return 0;
        }
        if (instantMode) {
            carry_ = 0.0;
            return currentAlarm;
        }

        const double m = RuntimeState::SanitizeMultiplier(multiplier);
        const double total = carry_ + m;
        const int wholeTicks = static_cast<int>(std::floor(total));
        carry_ = total - static_cast<double>(wholeTicks);

        if (wholeTicks >= currentAlarm) {
            carry_ = 0.0;
            return currentAlarm;
        }
        return wholeTicks;
    }

    double Carry() const noexcept { return carry_; }
    void Reset() noexcept { carry_ = 0.0; }

private:
    double carry_ = 0.0;
};

} // namespace TimerScaling
} // namespace fca::native
