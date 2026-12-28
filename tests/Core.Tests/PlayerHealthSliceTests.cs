using SandBox.Core;
using Xunit;

namespace Core.Tests;

/// <summary>
/// 体力の基本の値と保存（Issue #309 の最初の範囲）。最大 20・初期値 20・最小 0。
/// 出典は docs/superpowers/specs/2026-12-28-player-survival-numbers-design.md 第 1 節。
/// </summary>
public class PlayerHealthSliceTests
{
    private static PlayerState NewPlayer(int? health = null) => new(new WorldPos(0, 0, 0), statDefs: StatTestSupport.Base, savedStats: StatTestSupport.Saved(health: health));

    [Fact]
    public void NewPlayer_StartsAtMaxHealth20()
    {
        var state = NewPlayer();

        Assert.Equal(20, 20);
        Assert.Equal(20, state.Stat("health"));
    }

    [Fact]
    public void RestoreHealth_AddsAndClampsToMax()
    {
        var state = NewPlayer();
        state.AddStat("health", -(10));

        state.AddStat("health", 3);
        Assert.Equal(13, state.Stat("health"));

        state.AddStat("health", int.MaxValue);
        Assert.Equal(20, state.Stat("health"));
    }

    [Theory]
    [InlineData(0)]
    public void RestoreHealth_WithZero_LeavesHealthUnchanged(int amount)
    {
        var state = NewPlayer();
        state.AddStat("health", -(10));

        state.AddStat("health", amount);

        Assert.Equal(10, state.Stat("health"));
    }

    [Fact]
    public void RestoreHealth_WhileDead_DoesNothing()
    {
        var state = NewPlayer();
        state.AddStat("health", -(20));

        state.AddStat("health", 5);

        Assert.Equal(0, state.Stat("health"));
        Assert.True(state.IsDead);
    }

    [Fact]
    public void ReduceHealth_ClampsToZero()
    {
        var state = NewPlayer();

        state.AddStat("health", -(int.MaxValue));

        Assert.Equal(0, state.Stat("health"));
    }

    [Theory]
    [InlineData(13, 13)]
    [InlineData(0, 0)]
    [InlineData(99, 20)]
    [InlineData(-3, 0)]
    public void SavedHealth_IsClampedToRange(int saved, int expected)
    {
        Assert.Equal(expected, NewPlayer(saved).Stat("health"));
    }

    [Fact]
    public void WorldInfo_RoundTripsHealth() => WithPath(path =>
    {
        Assert.True(WorldInfoStore.Save(path, new WorldInfo(1, 0, 0, 0, 0, Health: 7)).Ok);

        Assert.Equal(7, WorldInfoStore.Load(path).Info!.Health);
    });

    [Fact]
    public void WorldInfo_OldFileWithoutHealth_LoadsAsNull() => WithPath(path =>
    {
        File.WriteAllText(path, "{\"Seed\":1,\"PlayerX\":0,\"PlayerY\":0,\"PlayerZ\":0,\"TickCount\":0}");

        var load = WorldInfoStore.Load(path);

        Assert.Equal(WorldInfoLoadStatus.Ok, load.Status);
        Assert.Null(load.Info!.Health);
    });

    [Fact]
    public void WorldInfo_SaveWithNullHealth_KeepsExistingValue() => WithPath(path =>
    {
        Assert.True(WorldInfoStore.Save(path, new WorldInfo(1, 0, 0, 0, 0, Health: 7)).Ok);

        Assert.True(WorldInfoStore.Save(path, new WorldInfo(1, 0, 0, 0, 1)).Ok);

        Assert.Equal(7, WorldInfoStore.Load(path).Info!.Health);
    });

    // #451: 死亡中の復帰の残り tick が world.json を通って読み戻せる。
    [Fact]
    public void WorldInfo_RespawnCountdown_RoundTrips() => WithPath(path =>
    {
        Assert.True(WorldInfoStore.Save(path, new WorldInfo(1, 0, 0, 0, 0, Health: 0, RespawnCountdown: 50)).Ok);

        Assert.Equal(50, WorldInfoStore.Load(path).Info!.RespawnCountdown);
    });

    private static void WithPath(Action<string> test)
    {
        var dir = Directory.CreateTempSubdirectory("health-").FullName;
        try
        {
            test(Path.Combine(dir, "world.json"));
        }
        finally
        {
            Directory.Delete(dir, recursive: true);
        }
    }
}
