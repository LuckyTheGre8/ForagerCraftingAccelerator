using ForagerCraftingAccelerator.Core.Configuration;
using Xunit;

namespace ForagerCraftingAccelerator.Core.Tests;

[Trait("Category", "Unit")]
public sealed class CraftingTimeScalerTests
{
    [Theory]
    [InlineData(1.0, 1.0)]
    [InlineData(2.0, 2.0)]
    [InlineData(5.0, 5.0)]
    [InlineData(10.0, 10.0)]
    [InlineData(25.0, 25.0)]
    [InlineData(50.0, 50.0)]
    [InlineData(100.0, 100.0)]
    [InlineData(2.5, 2.5)]
    [InlineData(0.0, 1.0)]
    [InlineData(-5.0, 1.0)]
    [InlineData(double.NaN, 1.0)]
    [InlineData(double.PositiveInfinity, 1.0)]
    [InlineData(99999.0, 1000.0)]
    public void ClampMultiplier_EnforcesSafeBounds(double input, double expected)
    {
        Assert.Equal(expected, CraftingTimeScaler.ClampMultiplier(input));
    }

    [Fact]
    public void ModelA_ProgressAccumulation_ScalesDeltaAndRespectsInstant()
    {
        Assert.Equal(1.0, CraftingTimeScaler.ScaleProgressIncrement(0.0, 0.2, 5.0, false, 10.0), 6);
        Assert.Equal(10.0, CraftingTimeScaler.ScaleProgressIncrement(2.0, 0.2, 5.0, true, 10.0), 6);
    }

    [Fact]
    public void ModelB_Countdown_NeverGoesNegative()
    {
        Assert.Equal(0.5, CraftingTimeScaler.ScaleCountdown(1.0, 0.1, 5.0, false), 6);
        Assert.Equal(0.0, CraftingTimeScaler.ScaleCountdown(0.2, 0.1, 10.0, false), 6);
        Assert.Equal(0.0, CraftingTimeScaler.ScaleCountdown(10.0, 0.1, 1.0, true), 6);
    }

    [Fact]
    public void ModelC_JobDuration_DividesOnceAndRespectsFloor()
    {
        Assert.Equal(2.0, CraftingTimeScaler.ScaleJobDuration(10.0, 5.0, false, 0.05), 6);
        Assert.Equal(0.05, CraftingTimeScaler.ScaleJobDuration(1.0, 100.0, false, 0.05), 6);
        Assert.Equal(0.05, CraftingTimeScaler.ScaleJobDuration(10.0, 1.0, true, 0.05), 6);
    }

    [Fact]
    public void ModelD_DeadlineMonotonic_NeverJumpsBackwardsWhenMultiplierDrops()
    {
        double now = 100.0;
        double d1 = CraftingTimeScaler.ScaleDeadlineMonotonic(110.0, now, 0.5, 10.0, false);
        Assert.True(d1 < 110.0);
        double d2 = CraftingTimeScaler.ScaleDeadlineMonotonic(d1, now + 0.5, 0.5, 2.0, false);
        Assert.True(d2 <= d1);
        Assert.Equal(now, CraftingTimeScaler.ScaleDeadlineMonotonic(110.0, now, 0.5, 1.0, true));
    }

    [Fact]
    public void ModelE_FrameAlarmAccumulator_HandlesFractionalAndStopsAtZero()
    {
        var acc = new FrameAlarmAccumulator();
        int alarm = 10;
        int t1 = acc.ConsumeTicks(alarm, 2.5, false); // 2, carry 0.5
        alarm -= t1;
        int t2 = acc.ConsumeTicks(alarm, 2.5, false); // 3, carry 0.0
        alarm -= t2;

        Assert.Equal(2, t1);
        Assert.Equal(3, t2);
        Assert.Equal(5, alarm);

        int instant = acc.ConsumeTicks(alarm, 1.0, true);
        Assert.Equal(5, instant);
        Assert.Equal(0.0, acc.Carry);
        Assert.Equal(0, acc.ConsumeTicks(0, 10.0, false));
    }
}
