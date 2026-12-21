using ForagerCraftingAccelerator.Core.Configuration;

namespace ForagerCraftingAccelerator.Core.Configuration;

/// <summary>
/// Pure crafting-time scaling formulas implementing INSTRUCTIONS.md §2.2 (Models A–E).
/// </summary>
public static class CraftingTimeScaler
{
    public static double ClampMultiplier(double multiplier)
    {
        if (double.IsNaN(multiplier) || double.IsInfinity(multiplier) || multiplier < AcceleratorConfig.MinMultiplier)
        {
            return AcceleratorConfig.MinMultiplier;
        }

        return Math.Min(multiplier, AcceleratorConfig.MaxMultiplier);
    }

    /// <summary>Model A: progress += delta * multiplier.</summary>
    public static double ScaleProgressIncrement(double currentProgress, double delta, double multiplier, bool instantMode, double targetProgress)
    {
        if (instantMode)
        {
            return Math.Max(currentProgress, targetProgress);
        }

        double m = ClampMultiplier(multiplier);
        double safeDelta = double.IsFinite(delta) && delta > 0 ? delta : 0.0;
        return currentProgress + (safeDelta * m);
    }

    /// <summary>Model B: remaining = max(0, remaining - delta * multiplier).</summary>
    public static double ScaleCountdown(double remaining, double delta, double multiplier, bool instantMode)
    {
        if (instantMode || remaining <= 0.0)
        {
            return 0.0;
        }

        double m = ClampMultiplier(multiplier);
        double safeDelta = double.IsFinite(delta) && delta > 0 ? delta : 0.0;
        return Math.Max(0.0, remaining - (safeDelta * m));
    }

    /// <summary>Model C: effective_duration = max(minSafeDuration, originalDuration / multiplier) (apply ONCE at job init).</summary>
    public static double ScaleJobDuration(double originalDuration, double multiplier, bool instantMode, double minSafeDuration = 0.0)
    {
        if (originalDuration <= 0.0 || !double.IsFinite(originalDuration))
        {
            return Math.Max(0.0, minSafeDuration);
        }
        if (instantMode)
        {
            return Math.Max(0.0, minSafeDuration);
        }

        double m = ClampMultiplier(multiplier);
        return Math.Max(minSafeDuration, originalDuration / m);
    }

    /// <summary>
    /// Model D: monotonically shorten an absolute deadline so lowering multiplier never jumps backwards.
    /// </summary>
    public static double ScaleDeadlineMonotonic(double deadline, double now, double delta, double multiplier, bool instantMode)
    {
        if (instantMode || deadline <= now)
        {
            return now;
        }

        double m = ClampMultiplier(multiplier);
        double safeDelta = double.IsFinite(delta) && delta > 0 ? delta : 0.0;
        double remaining = deadline - now;
        double extraAdvance = safeDelta * (m - 1.0);
        return deadline - Math.Min(remaining, extraAdvance);
    }

    /// <summary>Expected ideal completion duration accounting for frame granularity floor.</summary>
    public static double ComputeExpectedDurationWithFrameFloor(double baseDurationSeconds, double multiplier, bool instantMode, double fps = 60.0)
    {
        double frameFloor = fps > 0 ? 1.0 / fps : 0.0;
        if (instantMode)
        {
            return frameFloor;
        }

        double ideal = baseDurationSeconds / ClampMultiplier(multiplier);
        return Math.Max(ideal, frameFloor);
    }
}

/// <summary>
/// Model E: Fractional tick accumulator for integer frame-based counters / GameMaker alarms.
/// Guarantees exact-average fractional multipliers (e.g., 2.5x) and stops cleanly at zero.
/// </summary>
public sealed class FrameAlarmAccumulator
{
    private double _carry;

    public double Carry => _carry;

    public int ConsumeTicks(int currentAlarm, double multiplier, bool instantMode)
    {
        if (currentAlarm <= 0)
        {
            _carry = 0.0;
            return 0;
        }

        if (instantMode)
        {
            _carry = 0.0;
            return currentAlarm;
        }

        double m = CraftingTimeScaler.ClampMultiplier(multiplier);
        double total = _carry + m;
        int wholeTicks = (int)Math.Floor(total);
        _carry = total - wholeTicks;

        if (wholeTicks >= currentAlarm)
        {
            _carry = 0.0;
            return currentAlarm;
        }

        return wholeTicks;
    }

    public void Reset() => _carry = 0.0;
}
