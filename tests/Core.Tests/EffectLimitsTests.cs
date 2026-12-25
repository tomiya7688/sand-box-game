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

    [Fact]
    public void MaxTimerTicks_IsOneHourOfTicks()
    {
        // 設計 docs/superpowers/specs/2026-12-26-player-state-design.md の定数表: 条件 timer の上限は 72000（1 時間）
        Assert.Equal(72000, EffectLimits.MaxTimerTicks);
    }

    [Fact]
    public void TimerCondition_WithoutExplicitMax_UsesMaxTimerTicks()
    {
        // timer の上限は MaxTimerTicks。明示の上限は無いので、既定の上限が効く。
        string Json(int ticks) =>
            "{\"id\":\"t:x\",\"initial\":\"a\",\"states\":{\"a\":{\"transitions\":[{\"to\":\"b\",\"when\":{\"timer\":" + ticks + "}}]},\"b\":{}}}";

        var atMax = BehaviorJson.Parse(Json(EffectLimits.MaxTimerTicks), out var error1);
        Assert.NotNull(atMax);
        Assert.Equal("", error1);
        var timer = Assert.IsType<TimerCondition>(atMax!.States["a"].Transitions[0].When);
        Assert.Equal(EffectLimits.MaxTimerTicks, timer.Ticks);

        var over = BehaviorJson.Parse(Json(EffectLimits.MaxTimerTicks + 1), out var error2);
        Assert.Null(over);
        Assert.Contains("timer は 1 以上 72000 以下", error2);
    }
}
