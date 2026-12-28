using SandBox.Core;
using Xunit;

namespace Core.Tests;

/// <summary>
/// 死亡から 60 ticks 後の復帰（Issue #309 の 2 番目の範囲）。
/// 出典は docs/superpowers/specs/2026-12-28-player-survival-numbers-design.md 第 1 節。
/// </summary>
public class PlayerDeathRespawnSliceTests
{
    private static readonly WorldPos Home = new(8, 70, 8);

    private static PlayerState DeadPlayer()
    {
        var state = new PlayerState(Home, statDefs: StatTestSupport.Base);
        state.AddStat("health", -(20));
        return state;
    }

    private static void Tick(PlayerState state, int times)
    {
        for (var i = 0; i < times; i++)
        {
            state.TickRespawn();
        }
    }

    [Fact]
    public void Death_StartsCountdownAt60()
    {
        var state = new PlayerState(Home, statDefs: StatTestSupport.Base);
        Assert.Equal(0, state.RespawnCountdown);

        state.AddStat("health", -(19));
        Assert.Equal(0, state.RespawnCountdown);

        state.AddStat("health", -(1));
        Assert.Equal(60, state.RespawnCountdown);
    }

    [Fact]
    public void Countdown_DecreasesByOnePerTick()
    {
        var state = DeadPlayer();

        state.TickRespawn();
        Assert.Equal(59, state.RespawnCountdown);

        Tick(state, 58);
        Assert.Equal(1, state.RespawnCountdown);
        Assert.True(state.IsDead);
    }

    [Fact]
    public void Countdown_ReachingZero_RespawnsWithFullHealthAndResetsCount()
    {
        var state = DeadPlayer();
        state.AddStat("hunger", -(5));
        state.Add("item", 3);
        state.Position = new WorldPos(100, 40, -30);

        Tick(state, 60);

        Assert.False(state.IsDead);
        Assert.Equal(20, state.Stat("health"));
        Assert.Equal(20, state.Stat("hunger"));
        Assert.Equal(Home, state.Position);
        Assert.Equal(3, state.Count("item"));
        Assert.Equal(0, state.RespawnCountdown);
    }

    [Fact]
    public void DamageBeyondHealth_ClampsAtZero()
    {
        var state = new PlayerState(Home, statDefs: StatTestSupport.Base);

        state.AddStat("health", -(int.MaxValue));

        Assert.Equal(0, state.Stat("health"));
    }

    [Fact]
    public void DamageWhileDead_DoesNotRestartCountdown()
    {
        var state = DeadPlayer();
        Tick(state, 10);

        state.AddStat("health", -(5));

        Assert.Equal(50, state.RespawnCountdown);
    }

    [Fact]
    public void TickWhileAlive_DoesNothing()
    {
        var state = new PlayerState(Home, statDefs: StatTestSupport.Base);
        state.AddStat("health", -(3));
        var position = new WorldPos(1, 2, 3);
        state.Position = position;

        Tick(state, 100);

        Assert.Equal(17, state.Stat("health"));
        Assert.Equal(position, state.Position);
        Assert.Equal(0, state.RespawnCountdown);
    }

    [Fact]
    public void LoadedDeadPlayer_RestartsCountdownAt60()
    {
        var state = new PlayerState(Home, statDefs: StatTestSupport.Base, savedStats: new Dictionary<string, int> { ["health"] = 0 });

        Assert.Equal(60, state.RespawnCountdown);
    }

    [Fact]
    public void ManualRespawn_ResetsCountdown()
    {
        var state = DeadPlayer();

        state.Respawn();

        Assert.Equal(0, state.RespawnCountdown);
    }
}
