using SandBox.Core;
using Xunit;

namespace Core.Tests;

/// <summary>
/// 空腹の tick による減少（Issue #310）。1200 ticks ごとに 1 下がる。
/// 出典は docs/superpowers/specs/2026-12-28-player-survival-numbers-design.md 第 2 節の Ruling。
/// </summary>
public class HungerTickTests
{
    private static PlayerState NewPlayer(int? health = null, int? hunger = null) =>
        new(new WorldPos(0, 0, 0), statDefs: StatTestSupport.Base, savedStats: StatTestSupport.Saved(health, hunger));

    [Fact]
    public void AdvanceHungerTicks_1199Ticks_DoesNotChangeHunger()
    {
        var state = NewPlayer();

        state.AdvanceStatTicks(1199);

        Assert.Equal(20, state.Stat("hunger"));
    }

    [Fact]
    public void AdvanceHungerTicks_1200Ticks_ReducesHungerByOne()
    {
        var state = NewPlayer();

        state.AdvanceStatTicks(1200);

        Assert.Equal(19, state.Stat("hunger"));
    }

    [Fact]
    public void AdvanceHungerTicks_TwoCallsOf1200_ReducesHungerByTwo()
    {
        var state = NewPlayer();

        state.AdvanceStatTicks(1200);
        state.AdvanceStatTicks(1200);

        Assert.Equal(18, state.Stat("hunger"));
    }

    [Fact]
    public void AdvanceHungerTicks_DeadPlayer_IsNotReduced()
    {
        var state = NewPlayer(health: 0);

        state.AdvanceStatTicks(2400);

        Assert.Equal(20, state.Stat("hunger"));
    }

    [Fact]
    public void AdvanceHungerTicks_DoesNotGoBelowZero()
    {
        var state = NewPlayer(hunger: 1);

        state.AdvanceStatTicks(int.MaxValue);

        Assert.Equal(0, state.Stat("hunger"));
    }
}
