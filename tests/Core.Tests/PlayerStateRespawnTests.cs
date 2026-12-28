using SandBox.Core;
using Xunit;

namespace Core.Tests;

/// <summary>
/// PlayerState のリスポーン: 体力は初期値 20（最大 20）で始まり、Respawn() で初期値に戻し、
/// 位置をリスポーン地点へ移す。ダメージ源とリスポーンの契機は未決のため、ここでは扱わない。
/// 出典は仕様書 docs/superpowers/specs/2026-12-26-player-state-design.md 第 1 節、Issue #309。
/// </summary>
public class PlayerStateRespawnTests
{
    [Fact]
    public void Respawn_RestoresHealthToInitialValue_AndMovesToRespawnPosition()
    {
        var respawnPosition = new WorldPos(8, 70, 8);
        var state = new PlayerState(respawnPosition, statDefs: StatTestSupport.Base);

        Assert.Equal(20, state.Stat("health"));
        Assert.Equal(20, 20);

        state.AddStat("health", -(7));
        Assert.Equal(13, state.Stat("health"));

        state.Position = new WorldPos(100, 40, -30);
        state.Respawn();

        Assert.Equal(20, state.Stat("health"));
        Assert.Equal(respawnPosition, state.Position);
    }

    [Fact]
    public void ReduceHealth_WithNegativeAmount_LeavesHealthUnchanged()
    {
        var state = new PlayerState(new WorldPos(0, 0, 0), statDefs: StatTestSupport.Base);

        state.AddStat("health", -(-5));

        Assert.Equal(20, state.Stat("health"));
    }

    [Fact]
    public void AddStat_WithIntMinValue_ClampsAtZeroAndDies()
    {
        var state = new PlayerState(new WorldPos(0, 0, 0), statDefs: StatTestSupport.Base);

        state.AddStat("health", int.MinValue);

        Assert.Equal(0, state.Stat("health"));
        Assert.True(state.IsDead);
    }

    [Fact]
    public void ReduceHealth_LargerThanHealth_ClampsAtZero()
    {
        var state = new PlayerState(new WorldPos(0, 0, 0), statDefs: StatTestSupport.Base);

        state.AddStat("health", -(100));

        Assert.Equal(0, state.Stat("health"));
    }

    [Fact]
    public void ReduceHealth_ToZero_MarksPlayerAsDead()
    {
        var state = new PlayerState(new WorldPos(0, 0, 0), statDefs: StatTestSupport.Base);

        Assert.False(state.IsDead);

        state.AddStat("health", -(19));
        Assert.False(state.IsDead);

        state.AddStat("health", -(1));
        Assert.Equal(0, state.Stat("health"));
        Assert.True(state.IsDead);
    }

    [Fact]
    public void Respawn_AfterDeath_ClearsDeadAndRestoresFullHealthAtRespawnPosition()
    {
        var respawnPosition = new WorldPos(8, 70, 8);
        var state = new PlayerState(respawnPosition, statDefs: StatTestSupport.Base);

        state.AddStat("health", -(100));
        state.Position = new WorldPos(-50, 12, 60);
        Assert.True(state.IsDead);

        state.Respawn();

        Assert.False(state.IsDead);
        Assert.Equal(20, state.Stat("health"));
        Assert.Equal(respawnPosition, state.Position);
    }
}
