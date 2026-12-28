using SandBox.Core;
using Xunit;

namespace Core.Tests;

// 復活の tick では空腹が減らない（#310）。死亡中の tick は空腹を進めず、その tick に復帰しても空腹は変わらない。
// 1 tick の順序は Main.cs と同じ（BeforeRespawn → TickRespawn → AfterRespawn）。
public class StatReviveTickTests
{
    // StatTickOrderAtTransitionTests と同じ定義（空腹は 1 tick に 1 下がり、体力はリスポーンを持つ）。
    private static StatRegistry Defs()
    {
        var defs = new StatRegistry();
        defs.Register(new StatDefinition("hunger", "空腹", 0, 20, 1, new[] { new StatChange(1, -1, null) }, null));
        defs.Register(new StatDefinition("health", "体力", 0, 20, 20,
            new[] { new StatChange(1, -1, new StatBelowCondition("hunger", 1)) }, 60));
        return defs;
    }

    // Main.cs の 1 tick と同じ順序で進める。
    private static void StepOneTick(PlayerState state)
    {
        state.AdvanceStatTicks(1, StatTickPhase.BeforeRespawn);
        state.TickRespawn();
        state.AdvanceStatTicks(1, StatTickPhase.AfterRespawn);
    }

    [Fact]
    public void Respawn_Tick_DoesNotReduceHunger()
    {
        // 空腹 1 で倒れ、復帰まで残り 1 tick。この tick に復帰する。
        var state = new PlayerState(new WorldPos(0, 0, 0), statDefs: Defs(),
            savedStats: new Dictionary<string, int> { ["hunger"] = 1, ["health"] = 0 }, respawnCountdown: 1);
        Assert.True(state.IsDead);

        StepOneTick(state);

        Assert.False(state.IsDead);
        Assert.Equal(20, state.Stat("health"));
        Assert.Equal(1, state.Stat("hunger"));
    }
}
