using SandBox.Core;
using Xunit;

namespace Core.Tests;

public class EffectLimitsTests
{
    [Fact]
    public void MotionTrackerMaxTicks_IsTheSameValueAsEffectLimits()
    {
        // #9: 二つの上限は一つに統一する。将来ずれると書き込み後に例外になるため、同じ値を確かめる。
        Assert.Equal(EffectLimits.MaxTicks, MotionTracker.MaxTicks);
    }
}
