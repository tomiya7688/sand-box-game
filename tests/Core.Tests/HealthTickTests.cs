using SandBox.Core;
using Xunit;

namespace Core.Tests;

/// <summary>
/// 空腹による体力の変化（Issue #309）。空腹 0 の間は 80 ticks ごとに -1、18 以上の間は +1。
/// 出典は docs/superpowers/specs/2026-12-28-player-survival-numbers-design.md の Ruling（飢餓ダメージ、回復の速さ）。
/// </summary>
public class HealthTickTests
{
    private static PlayerState NewPlayer(int? health = null, int? hunger = null) =>
        new(new WorldPos(0, 0, 0), statDefs: StatTestSupport.Base, savedStats: StatTestSupport.Saved(health, hunger));

    [Theory]
    [InlineData(79, 20)]
    [InlineData(80, 19)]
    [InlineData(160, 18)]
    public void Starving_LosesOneHealthPer80Ticks(int ticks, int expected)
    {
        var state = NewPlayer(hunger: 0);

        state.AdvanceStatTicks(ticks);

        Assert.Equal(expected, state.Stat("health"));
    }

    [Theory]
    [InlineData(18, 11)]
    [InlineData(20, 11)]
    [InlineData(17, 10)]
    [InlineData(1, 10)]
    public void Health_RecoversOnlyWhenHungerIsAtLeast18(int hunger, int expected)
    {
        var state = NewPlayer(health: 10, hunger: hunger);

        state.AdvanceStatTicks(80);

        Assert.Equal(expected, state.Stat("health"));
        Assert.Equal(hunger, state.Stat("hunger"));
    }

    [Fact]
    public void Remainder_CarriesOverAcrossCalls()
    {
        var state = NewPlayer(hunger: 0);

        for (var i = 0; i < 80; i++) state.AdvanceStatTicks(1);

        Assert.Equal(19, state.Stat("health"));
    }

    [Fact]
    public void Recovery_DoesNotExceedMaxHealth()
    {
        var state = NewPlayer(health: 19);

        state.AdvanceStatTicks(int.MaxValue);

        Assert.Equal(20, state.Stat("health"));
    }

    [Fact]
    public void FullHealth_DoesNotStoreTicksForLaterRecovery()
    {
        var state = NewPlayer();
        state.AdvanceStatTicks(79);
        state.AddStat("health", -(5));

        state.AdvanceStatTicks(1);

        Assert.Equal(15, state.Stat("health"));
    }

    [Fact]
    public void SwitchingFromStarvingToRecovering_StartsCountingFromZero()
    {
        var state = NewPlayer(health: 10, hunger: 0);
        state.AdvanceStatTicks(79);
        state.AddStat("hunger", 20);

        state.AdvanceStatTicks(1);
        Assert.Equal(10, state.Stat("health"));

        state.AdvanceStatTicks(79);
        Assert.Equal(11, state.Stat("health"));
    }

    [Fact]
    public void LeavingStarvation_ClearsTheRemainder()
    {
        var state = NewPlayer(hunger: 0);
        state.AdvanceStatTicks(79);
        state.AddStat("hunger", 10);
        state.AdvanceStatTicks(1);
        state.AddStat("hunger", -(10));

        state.AdvanceStatTicks(79);

        Assert.Equal(20, state.Stat("health"));
    }

    [Fact]
    public void Starvation_KillsAndStartsRespawnCountdown()
    {
        var state = NewPlayer(health: 1, hunger: 0);

        state.AdvanceStatTicks(80);

        Assert.True(state.IsDead);
        Assert.Equal(PlayerState.RespawnDelayTicks, state.RespawnCountdown);
    }

    [Fact]
    public void Dead_DoesNotAdvance_AndRespawnClearsTheRemainder()
    {
        var state = NewPlayer(hunger: 0);
        state.AdvanceStatTicks(79);
        state.AddStat("health", -(20));

        state.AdvanceStatTicks(800);
        Assert.True(state.IsDead);
        Assert.Equal(PlayerState.RespawnDelayTicks, state.RespawnCountdown);

        state.Respawn();
        state.AddStat("hunger", -(20));
        state.AdvanceStatTicks(79);

        Assert.Equal(20, state.Stat("health"));
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-80)]
    [InlineData(int.MinValue)]
    public void NonPositiveTicks_DoNothing(int ticks)
    {
        var state = NewPlayer(hunger: 0);

        state.AdvanceStatTicks(ticks);

        Assert.Equal(20, state.Stat("health"));
    }

    [Fact]
    public void Main_AdvancesStatsInOrderEveryTick()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir != null && !File.Exists(Path.Combine(dir.FullName, "src", "Godot", "Main.cs"))) dir = dir.Parent;
        Assert.NotNull(dir);
        var source = MainSaveGateWiringTests.Code(File.ReadAllText(Path.Combine(dir!.FullName, "src", "Godot", "Main.cs")));

        // 空腹（リスポーンを持たない数値）→ 復帰の処理 → 体力（リスポーンを持つ数値）の順（1 tick の順序）
        Assert.Matches(@"_playerState\?\.AdvanceStatTicks\(1, StatTickPhase\.BeforeRespawn\);\s*_playerState\?\.TickRespawn\(\);\s*_playerState\?\.AdvanceStatTicks\(1, StatTickPhase\.AfterRespawn\);", source);
    }
}
