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
        var state = new PlayerState(respawnPosition);

        Assert.Equal(20, state.Health);
        Assert.Equal(20, state.MaxHealth);

        state.ReduceHealth(7);
        Assert.Equal(13, state.Health);

        state.Position = new WorldPos(100, 40, -30);
        state.Respawn();

        Assert.Equal(20, state.Health);
        Assert.Equal(respawnPosition, state.Position);
    }

    [Fact]
    public void ReduceHealth_WithNegativeAmount_LeavesHealthUnchanged()
    {
        var state = new PlayerState(new WorldPos(0, 0, 0));

        state.ReduceHealth(-5);

        Assert.Equal(20, state.Health);
    }

    [Fact]
    public void ReduceHealth_WithIntMinValue_LeavesHealthUnchanged()
    {
        var state = new PlayerState(new WorldPos(0, 0, 0));

        state.ReduceHealth(int.MinValue);

        Assert.Equal(20, state.Health);
    }

    [Fact]
    public void ReduceHealth_LargerThanHealth_ClampsAtZero()
    {
        var state = new PlayerState(new WorldPos(0, 0, 0));

        state.ReduceHealth(100);

        Assert.Equal(0, state.Health);
    }
}
