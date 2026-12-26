using SandBox.Core;
using Xunit;

namespace Core.Tests;

// 定期保存の巡回の振る舞いを固定する（既存テストと重複する分は書かない）。
// 既存: 再試行と諦め（AutosaveRunnerTests / AutosaveGiveUpTests）、成功での回数リセット（AutosaveRunnerTests / AutosaveGiveUpTests / AutosaveSweepEdgeTests / AutosaveRunnerEdgeTests）。
public class AutosavePatrolPinTests : IDisposable
{
    private readonly string _dir = Path.Combine(Path.GetTempPath(), "autosave_patrol_pin_" + Guid.NewGuid().ToString("N"));

    public void Dispose()
    {
        if (Directory.Exists(_dir)) Directory.Delete(_dir, true);
    }

    // 保存で必ず失敗するチャンク（状態名が上限を超える）と、成功するチャンクを作る
    private static (BlockRegistry reg, World world, Chunk bad) OneBadChunk()
    {
        var reg = new BlockRegistry();
        reg.Register(new BlockDefinition("base:stone", true, new Color32(1, 1, 1)));
        var world = new World(reg);
        var bad = new Chunk(new ChunkPos(0, 0));
        world.AddChunk(bad);
        bad.SetBehaviorState(0, 0, 0, new BlockBehaviorState(new string('a', BehaviorDefinition.MaxStateNameBytes + 1), 0, false, 0));
        bad.SaveDirty = true;
        return (reg, world, bad);
    }

    // (1) 1回目の失敗では、チャンクはダーティのまま読み込まれ続け、次の巡回で再度試される。
    // 直った後の巡回で保存され、ダーティが消える（失敗したチャンクを落とさない）
    [Fact]
    public void FirstFailure_KeepsChunkDirtyAndLoaded_NextPatrolRetriesAndSavesIt()
    {
        var (reg, world, bad) = OneBadChunk();
        var save = new WorldSaveService(_dir);
        var runner = new AutosaveRunner();

        var first = runner.Run(world, save, reg, int.MaxValue);
        Assert.Equal(new[] { bad.Pos }, first.Failed.ToArray());
        Assert.True(bad.SaveDirty);
        Assert.Contains(bad, world.LoadedChunks);
        Assert.Equal(0, runner.GaveUpCount);

        var second = runner.Run(world, save, reg, int.MaxValue);
        Assert.Equal(new[] { bad.Pos }, second.Failed.ToArray());
        Assert.True(bad.SaveDirty);

        // 原因が直ったら、次の巡回で保存される
        bad.SetBehaviorState(0, 0, 0, new BlockBehaviorState("ok", 0, false, 0));
        bad.SaveDirty = true;
        var third = runner.Run(world, save, reg, int.MaxValue);
        Assert.Empty(third.Failed);
        Assert.False(bad.SaveDirty);
        Assert.Contains(bad, world.LoadedChunks);
    }

    // (2) 上限の既定値は 5 で、5 回目の連続失敗で諦める。諦めの文に上限の回数（5 回）が出る
    [Fact]
    public void DefaultLimit_IsFive_AndGiveUpMessageStatesFive()
    {
        Assert.Equal(5, AutosaveRunner.DefaultMaxConsecutiveFailures);

        var (reg, world, bad) = OneBadChunk();
        var save = new WorldSaveService(_dir);
        var runner = new AutosaveRunner();

        for (int i = 1; i <= 4; i++)
        {
            var r = runner.Run(world, save, reg, int.MaxValue);
            Assert.Empty(r.GaveUp);
        }

        var fifth = runner.Run(world, save, reg, int.MaxValue);
        Assert.Equal(new[] { bad.Pos }, fifth.GaveUp.ToArray());
        Assert.NotNull(fifth.Message);
        Assert.Contains("5 回続けて失敗したので、保存を諦めた", fifth.Message);
    }
}
