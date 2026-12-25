using SandBox.Core;
using Xunit;

namespace Core.Tests;

/// <summary>
/// 定期保存の巡回の再現テスト（修正は未実施）。
/// 上限回数（5 回）連続で失敗したチャンクは、定期保存では再試行を止める。
/// 決定（Ruling）: 止めたチャンクも、後の巡回で再び試す（編集を失わないため）。警告は 1 チャンクにつき 1 回。
/// 現状はこれが満たされず、止めたチャンクは以後の巡回で一度も試されない。
/// </summary>
public class AutosaveSweepRegressionTests : IDisposable
{
    private readonly string _dir = Path.Combine(Path.GetTempPath(), "autosave_sweep_" + Guid.NewGuid().ToString("N"));

    public void Dispose()
    {
        if (Directory.Exists(_dir)) Directory.Delete(_dir, true);
    }

    [Fact]
    public void ChunkThatFailedFiveTimes_IsStillAttemptedOnALaterSweep()
    {
        var reg = new BlockRegistry();
        reg.Register(new BlockDefinition("base:stone", true, new Color32(1, 1, 1)));
        var world = new World(reg);
        var bad = new Chunk(new ChunkPos(0, 0));
        world.AddChunk(bad);
        // 保存で必ず失敗するチャンク（状態名が上限を超える）
        bad.SetBehaviorState(0, 0, 0, new BlockBehaviorState(new string('a', BehaviorDefinition.MaxStateNameBytes + 1), 0, false, 0));
        bad.SaveDirty = true;

        var save = new WorldSaveService(_dir);
        var runner = new AutosaveRunner();

        // 5 回連続で失敗させ、上限に達して再試行を止めさせる
        for (int i = 0; i < 5; i++) runner.Run(world, save, reg, int.MaxValue);
        Assert.Equal(1, runner.GaveUpCount);

        // 後の巡回では、止めたチャンクも再び試されるはず（失敗の一覧に入る）
        var later = runner.Run(world, save, reg, int.MaxValue);
        Assert.Equal(new[] { bad.Pos }, later.Failed.ToArray());
    }
}
