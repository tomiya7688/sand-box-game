using SandBox.Core;
using Xunit;

namespace Core.Tests;

/// <summary>
/// 空腹と復帰カウントの境界を探す（テストのみ。src/ は変更しない）。
/// 各テストの先頭コメントに FAIL-finding（失敗は発見として残す）か PASS-confirmed（期待どおりを確認）を書く。
/// </summary>
public class HungerRespawnEdgeHuntTests
{
    private static PlayerState Alive(int? hunger = null, int? health = null)
        => new(new WorldPos(0, 0, 0), statDefs: StatTestSupport.Base, savedStats: StatTestSupport.Saved(health, hunger));

    private static PlayerState Dead(int? hunger = null)
        => new(new WorldPos(0, 0, 0), statDefs: StatTestSupport.Base, savedStats: StatTestSupport.Saved(0, hunger));

    // PASS-confirmed: 0 tick は空腹を変えない。
    [Fact]
    public void AdvanceHungerTicks_Zero_DoesNotChangeHunger()
    {
        var state = Alive();

        state.AdvanceStatTicks(0);
        state.AdvanceStatTicks(0);

        Assert.Equal(20, state.Stat("hunger"));
    }

    // PASS-confirmed: 負の tick は空腹を変えず、端数も進めない。
    [Fact]
    public void AdvanceHungerTicks_Negative_DoesNotChangeHungerOrCarryRemainder()
    {
        var state = Alive();

        state.AdvanceStatTicks(-5000);
        Assert.Equal(20, state.Stat("hunger"));

        state.AdvanceStatTicks(1199);
        Assert.Equal(20, state.Stat("hunger"));

        state.AdvanceStatTicks(1);
        Assert.Equal(19, state.Stat("hunger"));
    }

    // PASS-confirmed: int.MaxValue を続けて与えても 0 で止まり、例外や負の値にならない。
    [Fact]
    public void AdvanceHungerTicks_VeryLargeRepeated_ClampsAtZeroWithoutOverflow()
    {
        var state = Alive();

        state.AdvanceStatTicks(int.MaxValue);
        state.AdvanceStatTicks(int.MaxValue);
        state.AdvanceStatTicks(int.MaxValue);

        // 空腹は 0 で止まる。空腹 0 の間は体力が減り続けるので、同じ tick 数で体力も尽きて倒れる（オーバーフローしない）。
        Assert.Equal(0, state.Stat("hunger"));
        Assert.Equal(0, state.Stat("health"));
        Assert.True(state.IsDead);
    }

    // 空腹 0 のまま生きている間は、空腹は 0 のまま。体力は 80 tick ごとに 1 減る（飢餓ダメージ）。1200 tick で 15 減って 5 になる。
    [Fact]
    public void AdvanceStatTicks_HungerZeroWhileAlive_KeepsHungerAtZeroAndStarvesHealth()
    {
        var state = Alive(hunger: 0);

        state.AdvanceStatTicks(1200);

        Assert.Equal(0, state.Stat("hunger"));
        Assert.Equal(5, state.Stat("health"));
        Assert.False(state.IsDead);
    }

    // PASS-confirmed: 生存中の TickRespawn は何もしない（カウントも位置も変わらない）。
    [Fact]
    public void TickRespawn_WhileAlive_DoesNothing()
    {
        var state = Alive(health: 5);
        state.Position = new WorldPos(7, 8, 9);

        state.TickRespawn();
        state.TickRespawn();

        Assert.Equal(0, state.RespawnCountdown);
        Assert.Equal(5, state.Stat("health"));
        Assert.Equal(new WorldPos(7, 8, 9), state.Position);
    }

    // PASS-confirmed: 復帰カウントの途中で Respawn すると、体力と空腹が戻り、カウントは消え、以後の TickRespawn は何もしない。
    [Fact]
    public void Respawn_WhileCountdownRunning_RestoresAndClearsCountdown()
    {
        var state = Dead(hunger: 4);
        state.TickRespawn();
        state.TickRespawn();
        Assert.Equal(PlayerState.RespawnDelayTicks - 2, state.RespawnCountdown);

        state.Respawn();
        Assert.False(state.IsDead);
        Assert.Equal(0, state.RespawnCountdown);
        Assert.Equal(20, state.Stat("health"));
        Assert.Equal(20, state.Stat("hunger"));

        state.TickRespawn();
        Assert.Equal(0, state.RespawnCountdown);
        Assert.Equal(20, state.Stat("health"));
    }

    // PASS-confirmed: 復帰カウントは 60 tick 目の TickRespawn で復帰する（59 では復帰しない）。
    [Fact]
    public void TickRespawn_RespawnsExactlyOnDelayTick()
    {
        var state = Dead();

        for (var i = 0; i < PlayerState.RespawnDelayTicks - 1; i++)
        {
            state.TickRespawn();
        }
        Assert.True(state.IsDead);

        state.TickRespawn();
        Assert.False(state.IsDead);
        Assert.Equal(20, state.Stat("health"));
    }

    // PASS-confirmed: 死亡中は AdvanceHungerTicks も RestoreHunger も効かない。
    [Fact]
    public void DeadPlayer_HungerAndRestoreAreIgnored()
    {
        var state = Dead(hunger: 10);

        state.AdvanceStatTicks(10_000);
        state.AddStat("hunger", 5);

        Assert.Equal(10, state.Stat("hunger"));
        Assert.True(state.IsDead);
    }

    // PASS-confirmed: 死亡中の ReduceHealth は復帰カウントを再設定しない（途中の残り tick を延ばさない）。
    [Fact]
    public void ReduceHealth_WhileDead_DoesNotResetCountdown()
    {
        var state = Dead();
        state.TickRespawn();
        state.TickRespawn();

        state.AddStat("health", -(100));

        Assert.Equal(PlayerState.RespawnDelayTicks - 2, state.RespawnCountdown);
    }

    // FAIL-finding: 死亡前の空腹の端数（1199 tick 分）が、リスポーン後も持ち越される。
    // 期待: リスポーンで空腹が満タンに戻ったら、次の空腹の減少は満タンからの 1200 tick 後になる。
    // 実際: 持ち越した端数のせいで、リスポーン直後の 1 tick で空腹が 1 下がる。
    [Fact]
    public void Respawn_ResetsHungerTickRemainder_SoNextDropNeedsFullInterval()
    {
        var state = Alive();
        state.AdvanceStatTicks(1199);
        Assert.Equal(20, state.Stat("hunger"));

        state.AddStat("health", -(state.Stat("health")));
        state.Respawn();
        Assert.Equal(20, state.Stat("hunger"));

        state.AdvanceStatTicks(1);
        Assert.Equal(20, state.Stat("hunger"));
    }

    // FAIL-finding (#451): 死亡中に 10 tick 進めて保存し読み込むと、残りのカウント（50）が 60 に戻る。
    // 期待: 読み込み後の復帰までの残り tick は、保存した値（50）のまま。
    [Fact]
    public void SaveThenLoad_DeadPlayer_KeepsRemainingCountdown()
    {
        var state = Dead(hunger: 12);
        for (var i = 0; i < 10; i++)
        {
            state.TickRespawn();
        }
        var savedCountdown = state.RespawnCountdown;
        Assert.Equal(PlayerState.RespawnDelayTicks - 10, savedCountdown);

        var loaded = new PlayerState(new WorldPos(3, 4, 5), respawnCountdown: savedCountdown, statDefs: StatTestSupport.Base, savedStats: new Dictionary<string, int> { ["health"] = state.Stat("health"), ["hunger"] = state.Stat("hunger") });

        Assert.Equal(savedCountdown, loaded.RespawnCountdown);
    }

    // PASS-confirmed: 死亡のまま保存して読み込むと、死亡のまま。空腹は tick で減らず、復帰は 60 tick 後。
    [Fact]
    public void SaveThenLoad_DeadPlayer_StaysDeadAndRespawnsAfterFullDelay()
    {
        var state = Dead(hunger: 12);

        var loaded = new PlayerState(new WorldPos(3, 4, 5), statDefs: StatTestSupport.Base, savedStats: new Dictionary<string, int> { ["health"] = state.Stat("health"), ["hunger"] = state.Stat("hunger") });
        loaded.AdvanceStatTicks(5000);

        Assert.True(loaded.IsDead);
        Assert.Equal(12, loaded.Stat("hunger"));
        Assert.Equal(PlayerState.RespawnDelayTicks, loaded.RespawnCountdown);

        for (var i = 0; i < PlayerState.RespawnDelayTicks; i++)
        {
            loaded.TickRespawn();
        }

        Assert.False(loaded.IsDead);
        Assert.Equal(20, loaded.Stat("hunger"));
        Assert.Equal(new WorldPos(3, 4, 5), loaded.Position);
    }
}
