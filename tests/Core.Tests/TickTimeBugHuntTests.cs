using SandBox.Core;
using Xunit;

namespace Core.Tests;

// ティック数の端の入力（無限大の経過時間、long の上限付近、負の開始ティック）を確かめる。
public class TickTimeBugHuntTests
{
    private static TickScheduler MakeScheduler(long startTick)
    {
        var reg = new BlockRegistry();
        var world = new World(reg);
        return new TickScheduler(world, reg, ticksPerSecond: 20, startTick: startTick);
    }

    // 無限大の経過時間を一度渡したあと、普通の経過時間でもティックが進み続けること
    [Fact]
    public void Advance_AfterInfiniteDelta_StillAdvancesTicks()
    {
        var sched = MakeScheduler(0);
        sched.Advance(double.PositiveInfinity);
        long before = sched.TickCount;

        sched.Advance(0.05);

        Assert.True(sched.TickCount > before,
            $"無限大の経過時間の後は、0.05 秒でティックが進むはず（before={before}, after={sched.TickCount}）");
    }

    // 上限付近から始めて進めても、ティック数が負に折り返さないこと
    [Fact]
    public void Advance_FromLongMaxTickCount_DoesNotWrapNegative()
    {
        var sched = MakeScheduler(long.MaxValue - 1);

        sched.Advance(0.1); // 2 ティック進む想定

        Assert.True(sched.TickCount >= long.MaxValue - 1,
            $"ティック数が上限で折り返して負になった（TickCount={sched.TickCount}）");
    }

    // 負のティック数から始めることは受け付けないこと（world.json は負の TickCount を読まない）
    [Fact]
    public void Constructor_NegativeStartTick_Throws()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => MakeScheduler(-1));
    }

    // 上限付近で始まった移動記録は、開始直後に捨てられないこと（StartTick + Ticks が折り返さない）
    [Fact]
    public void MotionPrune_RecordStartedNearLongMax_IsNotExpiredAtStart()
    {
        var tracker = new MotionTracker();
        var from = new WorldPos(0, 0, 0);
        var to = new WorldPos(1, 0, 0);
        long start = long.MaxValue - 1;
        tracker.Add(new MotionRecord(from, to, 1, start, 5));

        var expired = tracker.Prune(start);

        Assert.Empty(expired);
        Assert.Single(tracker.Records);
    }
}
