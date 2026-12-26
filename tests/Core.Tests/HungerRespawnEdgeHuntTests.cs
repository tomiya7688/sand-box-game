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
        => new(new WorldPos(0, 0, 0), hunger: hunger, health: health);

    private static PlayerState Dead(int? hunger = null)
        => new(new WorldPos(0, 0, 0), health: 0, hunger: hunger);

    // PASS-confirmed: 0 tick は空腹を変えない。
    [Fact]
    public void AdvanceHungerTicks_Zero_DoesNotChangeHunger()
    {
        var state = Alive();

        state.AdvanceHungerTicks(0);
        state.AdvanceHungerTicks(0);

        Assert.Equal(20, state.Hunger);
    }

    // PASS-confirmed: 負の tick は空腹を変えず、端数も進めない。
    [Fact]
    public void AdvanceHungerTicks_Negative_DoesNotChangeHungerOrCarryRemainder()
    {
        var state = Alive();

        state.AdvanceHungerTicks(-5000);
        Assert.Equal(20, state.Hunger);

        state.AdvanceHungerTicks(1199);
        Assert.Equal(20, state.Hunger);

        state.AdvanceHungerTicks(1);
        Assert.Equal(19, state.Hunger);
    }

    // PASS-confirmed: int.MaxValue を続けて与えても 0 で止まり、例外や負の値にならない。
    [Fact]
    public void AdvanceHungerTicks_VeryLargeRepeated_ClampsAtZeroWithoutOverflow()
    {
        var state = Alive();

        state.AdvanceHungerTicks(int.MaxValue);
        state.AdvanceHungerTicks(int.MaxValue);
        state.AdvanceHungerTicks(int.MaxValue);

        Assert.Equal(0, state.Hunger);
        Assert.False(state.IsDead);
    }

    // PASS-confirmed: 空腹 0 のまま生きている間は、tick を与えても空腹は 0 のまま、体力も変わらない（飢餓ダメージはまだ無い）。
    [Fact]
    public void AdvanceHungerTicks_HungerAlreadyZeroWhileAlive_StaysZeroAndHealthUnchanged()
    {
        var state = Alive(hunger: 0);

        state.AdvanceHungerTicks(1200);
        state.AdvanceHungerTicks(5000);

        Assert.Equal(0, state.Hunger);
        Assert.Equal(PlayerState.InitialHealth, state.Health);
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
        Assert.Equal(5, state.Health);
        Assert.Equal(new WorldPos(7, 8, 9), state.Position);
    }

    // FAIL-finding: 生存中の Respawn が、位置を戻し、体力と空腹を満タンにしてしまう。
    // 期待: 死亡していないプレイヤーには Respawn で何も起きない（体力・空腹・位置を変えない）。
    [Fact]
    public void Respawn_WhileAlive_DoesNotTeleportOrRefillStats()
    {
        var state = Alive(hunger: 3, health: 7);
        state.Position = new WorldPos(50, 50, 50);

        state.Respawn();

        Assert.Equal(7, state.Health);
        Assert.Equal(3, state.Hunger);
        Assert.Equal(new WorldPos(50, 50, 50), state.Position);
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
        Assert.Equal(PlayerState.InitialHealth, state.Health);
        Assert.Equal(PlayerState.InitialHunger, state.Hunger);

        state.TickRespawn();
        Assert.Equal(0, state.RespawnCountdown);
        Assert.Equal(PlayerState.InitialHealth, state.Health);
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
        Assert.Equal(PlayerState.InitialHealth, state.Health);
    }

    // PASS-confirmed: 死亡中は AdvanceHungerTicks も RestoreHunger も効かない。
    [Fact]
    public void DeadPlayer_HungerAndRestoreAreIgnored()
    {
        var state = Dead(hunger: 10);

        state.AdvanceHungerTicks(10_000);
        state.RestoreHunger(5);

        Assert.Equal(10, state.Hunger);
        Assert.True(state.IsDead);
    }

    // PASS-confirmed: 死亡中の ReduceHealth は復帰カウントを再設定しない（途中の残り tick を延ばさない）。
    [Fact]
    public void ReduceHealth_WhileDead_DoesNotResetCountdown()
    {
        var state = Dead();
        state.TickRespawn();
        state.TickRespawn();

        state.ReduceHealth(100);

        Assert.Equal(PlayerState.RespawnDelayTicks - 2, state.RespawnCountdown);
    }

    // FAIL-finding: 死亡前の空腹の端数（1199 tick 分）が、リスポーン後も持ち越される。
    // 期待: リスポーンで空腹が満タンに戻ったら、次の空腹の減少は満タンからの 1200 tick 後になる。
    // 実際: 持ち越した端数のせいで、リスポーン直後の 1 tick で空腹が 1 下がる。
    [Fact]
    public void Respawn_ResetsHungerTickRemainder_SoNextDropNeedsFullInterval()
    {
        var state = Alive();
        state.AdvanceHungerTicks(1199);
        Assert.Equal(20, state.Hunger);

        state.ReduceHealth(state.Health);
        state.Respawn();
        Assert.Equal(20, state.Hunger);

        state.AdvanceHungerTicks(1);
        Assert.Equal(20, state.Hunger);
    }

    // FAIL-finding: 死亡中に進んだ復帰カウントが、保存と読み込みで最初からに戻る（保存されない）。
    // 期待: 残り 10 tick で保存して読み込んだら、残り 10 tick のまま（60 に戻らない）。
    // 注: src のコメントは「0 のときは死亡中として最初から始める」と書いている。その設計と食い違うかどうかは判断が要る。
    [Fact]
    public void SaveThenLoad_DeadPlayer_KeepsRemainingCountdown()
    {
        var state = Dead();
        for (var i = 0; i < PlayerState.RespawnDelayTicks - 10; i++)
        {
            state.TickRespawn();
        }
        Assert.Equal(10, state.RespawnCountdown);

        var loaded = new PlayerState(new WorldPos(0, 0, 0), health: state.Health, hunger: state.Hunger);

        Assert.Equal(10, loaded.RespawnCountdown);
    }

    // PASS-confirmed: 死亡のまま保存して読み込むと、死亡のまま。空腹は tick で減らず、復帰は 60 tick 後。
    [Fact]
    public void SaveThenLoad_DeadPlayer_StaysDeadAndRespawnsAfterFullDelay()
    {
        var state = Dead(hunger: 12);

        var loaded = new PlayerState(new WorldPos(3, 4, 5), health: state.Health, hunger: state.Hunger);
        loaded.AdvanceHungerTicks(5000);

        Assert.True(loaded.IsDead);
        Assert.Equal(12, loaded.Hunger);
        Assert.Equal(PlayerState.RespawnDelayTicks, loaded.RespawnCountdown);

        for (var i = 0; i < PlayerState.RespawnDelayTicks; i++)
        {
            loaded.TickRespawn();
        }

        Assert.False(loaded.IsDead);
        Assert.Equal(PlayerState.InitialHunger, loaded.Hunger);
        Assert.Equal(new WorldPos(3, 4, 5), loaded.Position);
    }
}
