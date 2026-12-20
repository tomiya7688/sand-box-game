using SandBox.Core;
using Xunit;

namespace Core.Tests;

public class MotionProgressTests
{
    private static MotionRecord Rec(long start = 10, int ticks = 4) =>
        new(new WorldPos(0, 0, 0), new WorldPos(1, 0, 0), 1, start, ticks);

    [Fact]
    public void Progress_AtStartTick_IsZero() => Assert.Equal(0.0, Rec().Progress(10, 0.0));

    [Fact]
    public void Progress_AtExpiryTick_IsOne() => Assert.Equal(1.0, Rec().Progress(14, 0.0));

    [Fact]
    public void Progress_Midway_UsesTickFraction() => Assert.Equal(0.5, Rec().Progress(11, 1.0), 9);

    [Fact]
    public void Progress_IsClampedOutsideRange()
    {
        Assert.Equal(0.0, Rec().Progress(3, 0.5));
        Assert.Equal(1.0, Rec().Progress(99, 0.5));
        Assert.Equal(1.0, Rec().Progress(13, 5.0)); // 端数が大きすぎても 1 を超えない
    }

    [Fact]
    public void Progress_TenTicksInOneFrame_LandsExactlyOnExpiry()
    {
        var r = Rec(start: 5, ticks: 10);
        // 1 フレームで 10 ティック進んでも、期限のティックでちょうど 1 になる
        Assert.True(r.Progress(14, 0.0) < 1.0);
        Assert.Equal(1.0, r.Progress(15, 0.0));
    }
}
