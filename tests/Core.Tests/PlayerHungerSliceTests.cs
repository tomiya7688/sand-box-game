using SandBox.Core;
using Xunit;

namespace Core.Tests;

/// <summary>
/// 空腹の基本の値と保存（Issue #310 の最初の範囲）。最大 20・初期値 20・最小 0。
/// 出典は docs/superpowers/specs/2026-12-28-player-survival-numbers-design.md 第 2 節。
/// 他のゲームの値は記憶に基づく（Web では未確認）。
/// </summary>
public class PlayerHungerSliceTests
{
    private static PlayerState NewPlayer(int? hunger = null) => new(new WorldPos(0, 0, 0), statDefs: StatTestSupport.Base, savedStats: StatTestSupport.Saved(hunger: hunger));

    [Fact]
    public void NewPlayer_StartsAtMaxHunger20()
    {
        var state = NewPlayer();

        Assert.Equal(20, 20);
        Assert.Equal(20, state.Stat("hunger"));
    }

    [Fact]
    public void ReduceHunger_SubtractsAndClampsToZero()
    {
        var state = NewPlayer();

        state.AddStat("hunger", -(3));
        Assert.Equal(17, state.Stat("hunger"));

        state.AddStat("hunger", -(int.MaxValue));
        Assert.Equal(0, state.Stat("hunger"));
    }

    [Fact]
    public void RestoreHunger_AddsAndClampsToMax()
    {
        var state = NewPlayer(10);

        state.AddStat("hunger", 3);
        Assert.Equal(13, state.Stat("hunger"));

        state.AddStat("hunger", int.MaxValue);
        Assert.Equal(20, state.Stat("hunger"));
    }

    [Theory]
    [InlineData(0)]
    public void ZeroAmount_LeavesHungerUnchanged(int amount)
    {
        var state = NewPlayer(10);

        state.AddStat("hunger", amount);

        Assert.Equal(10, state.Stat("hunger"));
    }

    [Fact]
    public void RestoreHunger_WhileDead_DoesNothing()
    {
        var state = NewPlayer(10);
        state.AddStat("health", -(20));

        state.AddStat("hunger", 5);

        Assert.Equal(10, state.Stat("hunger"));
    }

    [Fact]
    public void Respawn_ResetsHunger()
    {
        var state = NewPlayer(0);

        state.Respawn();

        Assert.Equal(20, state.Stat("hunger"));
    }

    [Theory]
    [InlineData(13, 13)]
    [InlineData(0, 0)]
    [InlineData(99, 20)]
    [InlineData(-3, 0)]
    public void SavedHunger_IsClampedToRange(int saved, int expected)
    {
        Assert.Equal(expected, NewPlayer(saved).Stat("hunger"));
    }

    [Fact]
    public void WorldInfo_RoundTripsHunger() => WithPath(path =>
    {
        Assert.True(WorldInfoStore.Save(path, new WorldInfo(1, 0, 0, 0, 0, Hunger: 7)).Ok);

        Assert.Equal(7, WorldInfoStore.Load(path).Info!.Hunger);
    });

    [Fact]
    public void WorldInfo_OldFileWithoutHunger_GivesDefault() => WithPath(path =>
    {
        File.WriteAllText(path, "{\"Seed\":1,\"PlayerX\":0,\"PlayerY\":0,\"PlayerZ\":0,\"TickCount\":0}");

        var load = WorldInfoStore.Load(path);

        Assert.Equal(WorldInfoLoadStatus.Ok, load.Status);
        Assert.Null(load.Info!.Hunger);
        Assert.Equal(20, NewPlayer(load.Info.Hunger).Stat("hunger"));
    });

    [Fact]
    public void WorldInfo_SaveWithNullHunger_OmitsFieldOrKeepsExistingValue() => WithPath(path =>
    {
        Assert.True(WorldInfoStore.Save(path, new WorldInfo(1, 0, 0, 0, 0)).Ok);
        Assert.DoesNotContain("Hunger", File.ReadAllText(path));

        Assert.True(WorldInfoStore.Save(path, new WorldInfo(1, 0, 0, 0, 1, Hunger: 7)).Ok);
        Assert.True(WorldInfoStore.Save(path, new WorldInfo(1, 0, 0, 0, 2)).Ok);

        Assert.Equal(7, WorldInfoStore.Load(path).Info!.Hunger);
    });

    private static void WithPath(Action<string> test)
    {
        var dir = Directory.CreateTempSubdirectory("hunger-").FullName;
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
