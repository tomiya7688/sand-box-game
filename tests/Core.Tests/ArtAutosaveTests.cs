using SandBox.Core;
using Xunit;

namespace Core.Tests;

// Issue #495: 定期保存の再試行は有限であること（失敗後も無制限にならない）と、
// 閉じる時の結果が「未保存の変更が残る」ことを伝えること。
public class ArtAutosaveTests : IDisposable
{
    private readonly string _dir = Path.Combine(Path.GetTempPath(), "art_autosave_" + Guid.NewGuid().ToString("N"));

    public void Dispose()
    {
        if (Directory.Exists(_dir)) Directory.Delete(_dir, true);
    }

    // 保存で必ず失敗するチャンク（状態名が上限を超える）と、成功する通常のダーティなチャンクを作る
    private static (BlockRegistry reg, World world, Chunk bad, List<Chunk> good) Chunks(int goodCount)
    {
        var reg = new BlockRegistry();
        reg.Register(new BlockDefinition("base:stone", true, new Color32(1, 1, 1)));
        var world = new World(reg);
        var bad = new Chunk(new ChunkPos(0, 0));
        world.AddChunk(bad);
        bad.SetBehaviorState(0, 0, 0, new BlockBehaviorState(new string('a', BehaviorDefinition.MaxStateNameBytes + 1), 0, false, 0));
        bad.SaveDirty = true;
        var good = new List<Chunk>();
        for (int i = 1; i <= goodCount; i++)
        {
            var c = new Chunk(new ChunkPos(i, 0));
            world.AddChunk(c);
            c.SaveDirty = true;
            good.Add(c);
        }
        return (reg, world, bad, good);
    }

    // (a) 保存に失敗した後の定期保存は、失敗するチャンクを上限回数までしか試さない。
    // 持ち越し（Pending）が残っても、定期保存が上限無しで全件を何度も試すことにはならない（Main の _savePending と同じ呼び方）。
    [Fact]
    public void AfterFailedSave_PeriodicSaveAttemptsFailingChunkOnlyUpToTheCap()
    {
        // 定期保存の 1 回の上限（Main.MaxChunksPerPeriodicSave）より多くダーティなチャンクを置き、持ち越しを発生させる
        var (reg, world, bad, _) = Chunks(goodCount: 20);
        var save = new WorldSaveService(_dir);
        var runner = new AutosaveRunner();
        const int periodicCap = 16;

        int badAttempts = 0;
        bool savePending = true; // 初回の失敗を含め、Main は Pending > 0 の間は上限無しで回す
        for (int round = 0; round < 40; round++)
        {
            var r = runner.Run(world, save, reg, savePending ? int.MaxValue : periodicCap);
            savePending = r.Pending > 0;
            if (r.Failed.Contains(bad.Pos) || r.GaveUp.Contains(bad.Pos)) badAttempts++;
        }

        Assert.True(badAttempts <= AutosaveRunner.DefaultMaxConsecutiveFailures,
            $"失敗するチャンクを {badAttempts} 回試した（上限 {AutosaveRunner.DefaultMaxConsecutiveFailures} 回を超えた）");
        Assert.Equal(1, runner.GaveUpCount);
        // 諦めた後は持ち越しが 0 になり、定期保存は上限の 16 チャンクに戻る
        Assert.False(savePending);
    }

    // (b) 閉じる時の保存で失敗したら、結果の文が「未保存の変更が残る（終了すると失われる）」と伝える。
    [Fact]
    public void CloseSave_WhenChunkFails_ResultSaysUnsavedChangesWillBeLost()
    {
        var (reg, world, bad, _) = Chunks(goodCount: 1);
        var result = new AutosaveRunner().Run(world, new WorldSaveService(_dir), reg, int.MaxValue, retryGaveUp: true);

        Assert.Equal(new[] { bad.Pos }, result.Failed.ToArray());
        Assert.NotNull(result.Message);
        Assert.Contains("未保存", result.Message);
        Assert.Contains("失われ", result.Message);
        Assert.Contains("もう一度閉じると終了する", result.Message);
    }
}
