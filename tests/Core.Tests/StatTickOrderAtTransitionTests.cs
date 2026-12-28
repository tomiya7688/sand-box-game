using SandBox.Core;
using Xunit;

namespace Core.Tests;

// 1 tick の順序: 空腹（リスポーンを持たない数値）→ 復帰の処理 → 体力（リスポーンを持つ数値）。
// 体力の変化は、空腹がその tick に 0 になったら同じ tick から始まる（次の tick ではない）。
public class StatTickOrderAtTransitionTests
{
    // 空腹は 1 tick に 1 下がる。体力は空腹が 1 未満の間、1 tick に 1 下がる（テスト用の小さな周期）。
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
    public void HealthDrain_StartsOnTheSameTickHungerReachesZero()
    {
        var state = new PlayerState(new WorldPos(0, 0, 0), statDefs: Defs(), savedStats: new Dictionary<string, int> { ["hunger"] = 1, ["health"] = 20 });

        StepOneTick(state);

        Assert.Equal(0, state.Stat("hunger"));
        Assert.Equal(19, state.Stat("health"));
    }

    [Fact]
    public void HealthDrain_IsNotDelayedByOneTickAtTheTransition()
    {
        var state = new PlayerState(new WorldPos(0, 0, 0), statDefs: Defs(), savedStats: new Dictionary<string, int> { ["hunger"] = 1, ["health"] = 20 });

        StepOneTick(state);
        var afterFirst = state.Stat("health");
        StepOneTick(state);

        Assert.Equal(19, afterFirst);
        Assert.Equal(18, state.Stat("health"));
    }

    [Fact]
    public void AllStatsInOneCall_StillReadPreTickValues()
    {
        // 既定（All）の 1 回の呼び出しは、この呼び出しの前の値で条件を決める（従来どおり）
        var state = new PlayerState(new WorldPos(0, 0, 0), statDefs: Defs(), savedStats: new Dictionary<string, int> { ["hunger"] = 1, ["health"] = 20 });

        state.AdvanceStatTicks(1);

        Assert.Equal(0, state.Stat("hunger"));
        Assert.Equal(20, state.Stat("health"));
    }
}
