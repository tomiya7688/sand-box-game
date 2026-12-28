using SandBox.Core;
using Xunit;

namespace Core.Tests;

/// <summary>
/// 体力（health）と空腹（hunger）が mods/base/stats の JSON から読まれ、PlayerState が汎用の数値として動かすことを確かめる。
/// 設計: 空腹は 1200 tick ごとに 1 下がる。体力は空腹 0 の間 80 tick ごとに 1 下がり、空腹 18 以上の間 80 tick ごとに 1 回復する。
/// 体力が 0 になると倒れ、60 tick 後に全部の数値が初期値に戻って復帰する。
/// </summary>
public class PlayerStatModTests
{
    private static readonly WorldPos Spawn = new(8, 70, 8);

    private static PlayerState NewPlayer() => new(Spawn, statDefs: StatTestSupport.Base);

    [Fact]
    public void HungerLoadsFromModStatJson()
    {
        Assert.True(StatTestSupport.Base.TryGet("hunger", out var def));

        Assert.Equal(0, def.Min);
        Assert.Equal(20, def.Max);
        Assert.Equal(20, def.Initial);
        Assert.Null(def.RespawnAfter);
        var change = Assert.Single(def.Change);
        Assert.Equal(1200, change.Every);
        Assert.Equal(-1, change.Add);
    }

    [Fact]
    public void HealthLoadsFromModStatJson()
    {
        Assert.True(StatTestSupport.Base.TryGet("health", out var def));

        Assert.Equal(0, def.Min);
        Assert.Equal(20, def.Max);
        Assert.Equal(20, def.Initial);
        Assert.Equal(60, def.RespawnAfter);
        Assert.Equal(2, def.Change.Count);
        Assert.Equal(80, def.Change[0].Every);
        Assert.Equal(-1, def.Change[0].Add);
        Assert.NotNull(def.Change[0].When);
        Assert.Equal(80, def.Change[1].Every);
        Assert.Equal(1, def.Change[1].Add);
        Assert.NotNull(def.Change[1].When);
    }

    [Fact]
    public void HungerDropsOnePerEvery1200Ticks()
    {
        var player = NewPlayer();

        player.AdvanceStatTicks(1199);
        Assert.Equal(20, player.Stat("hunger"));

        player.AdvanceStatTicks(1);
        Assert.Equal(19, player.Stat("hunger"));
    }

    [Fact]
    public void HungerRemainderCarriesAcrossCalls()
    {
        var player = NewPlayer();

        player.AdvanceStatTicks(1000);
        Assert.Equal(20, player.Stat("hunger"));

        player.AdvanceStatTicks(1000);
        Assert.Equal(19, player.Stat("hunger"));

        // 端数は 800（2000 - 1200）。あと 400 tick で次の 1 が入る。
        player.AdvanceStatTicks(399);
        Assert.Equal(19, player.Stat("hunger"));

        player.AdvanceStatTicks(1);
        Assert.Equal(18, player.Stat("hunger"));
    }

    [Fact]
    public void HealthDropsEvery80WhenHungerZero()
    {
        var player = NewPlayer();
        player.AddStat("hunger", -20);
        Assert.Equal(0, player.Stat("hunger"));

        player.AdvanceStatTicks(79);
        Assert.Equal(20, player.Stat("health"));

        player.AdvanceStatTicks(1);
        Assert.Equal(19, player.Stat("health"));
    }

    [Fact]
    public void HealthRegensEvery80WhenHungerAtLeast18()
    {
        var player = NewPlayer();
        player.AddStat("health", -10);
        Assert.Equal(20, player.Stat("hunger"));

        player.AdvanceStatTicks(79);
        Assert.Equal(10, player.Stat("health"));

        player.AdvanceStatTicks(1);
        Assert.Equal(11, player.Stat("health"));
    }

    [Fact]
    public void RegenDoesNotReduceHunger()
    {
        var player = NewPlayer();
        player.AddStat("health", -19);

        player.AdvanceStatTicks(400);

        Assert.Equal(6, player.Stat("health"));
        Assert.Equal(20, player.Stat("hunger"));
    }

    [Fact]
    public void RespawnStatAtMinDiesThenRespawnsAfter60()
    {
        var player = NewPlayer();
        player.AddStat("health", -20);
        Assert.True(player.IsDead);
        Assert.Equal(60, player.RespawnCountdown);

        for (var i = 0; i < 59; i++) player.TickRespawn();
        Assert.True(player.IsDead);

        player.TickRespawn();
        Assert.False(player.IsDead);
        Assert.Equal(20, player.Stat("health"));
    }

    [Fact]
    public void RespawnResetsAllStatsToInitial()
    {
        var player = NewPlayer();
        player.AddStat("hunger", -5);
        player.AddStat("health", -20);
        player.Position = new WorldPos(100, 40, -30);

        player.Respawn();

        Assert.Equal(20, player.Stat("health"));
        Assert.Equal(20, player.Stat("hunger"));
        Assert.False(player.IsDead);
        Assert.Equal(player.RespawnPosition, player.Position);
    }

    [Fact]
    public void LegacyHealthHungerSaveKeysLoad()
    {
        // 旧い保存（Health / Hunger の欄）を、保存の読込側で数値の辞書へ変える。PlayerState 自体は旧の欄を知らない。
        var info = new WorldInfo(1, 0, 0, 0, 0, Health: 7, Hunger: 3);

        var player = new PlayerState(Spawn, statDefs: StatTestSupport.Base, savedStats: WorldInfo.SavedStats(info));

        Assert.Equal(7, player.Stat("health"));
        Assert.Equal(3, player.Stat("hunger"));
    }
}
