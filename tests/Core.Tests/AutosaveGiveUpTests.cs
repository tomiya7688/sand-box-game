using SandBox.Core;
using Xunit;

namespace Core.Tests;

// 定期保存の「諦め」の挙動を固定する。現在の実装（AutosaveRunner）が何をしているかを書く。
// 「諦め」はチャンク単位（実行全体は止まらない）。定期保存ではそのチャンクを試さず、終了時の全件保存（retryGaveUp）だけが再試行する。
public class AutosaveGiveUpTests : IDisposable
{
    private readonly string _dir = Path.Combine(Path.GetTempPath(), "autosave_giveup_" + Guid.NewGuid().ToString("N"));

    public void Dispose()
    {
        if (Directory.Exists(_dir)) Directory.Delete(_dir, true);
    }

    private static (BlockRegistry reg, World world, Chunk good, Chunk bad) TwoChunks()
    {
        var reg = new BlockRegistry();
        reg.Register(new BlockDefinition("base:stone", true, new Color32(1, 1, 1)));
        var world = new World(reg);
        var bad = new Chunk(new ChunkPos(0, 0));
        var good = new Chunk(new ChunkPos(1, 0));
        world.AddChunk(bad);
        world.AddChunk(good);
        MakeBad(bad);
        good.SaveDirty = true;
        return (reg, world, good, bad);
    }

    // 保存で必ず失敗する状態（状態名が上限を超える）にして、ダーティにする
    private static void MakeBad(Chunk bad)
    {
        bad.SetBehaviorState(0, 0, 0, new BlockBehaviorState(new string('a', BehaviorDefinition.MaxStateNameBytes + 1), 0, false, 0));
        bad.SaveDirty = true;
    }

    // 保存で成功する状態にして、ダーティにする
    private static void MakeGood(Chunk bad)
    {
        bad.SetBehaviorState(0, 0, 0, new BlockBehaviorState("ok", 0, false, 0));
        bad.SaveDirty = true;
    }

    // (1) 連続5回失敗で、そのチャンクは諦めの状態に入る。実行は止まらず、もう一方のチャンクは保存される
    [Fact]
    public void FiveConsecutiveFailures_GiveUpThatChunkOnly_AndRunnerKeepsSavingOthers()
    {
        var (reg, world, good, bad) = TwoChunks();
        var save = new WorldSaveService(_dir);
        var runner = new AutosaveRunner();

        for (int i = 1; i <= 4; i++)
        {
            var r = runner.Run(world, save, reg, int.MaxValue);
            Assert.Equal(new[] { bad.Pos }, r.Failed.ToArray());
            Assert.Empty(r.GaveUp);
        }

        var fifth = runner.Run(world, save, reg, int.MaxValue);
        Assert.Equal(new[] { bad.Pos }, fifth.GaveUp.ToArray());
        Assert.Equal(1, runner.GaveUpCount);
        Assert.False(good.SaveDirty);
        Assert.Contains("諦めた", fifth.Message);
    }

    // (2) 失敗の途中で成功すると、連続失敗の数はリセットされる（4回失敗→成功→4回失敗では諦めない）
    [Fact]
    public void SuccessBetweenFailures_ResetsTheConsecutiveCount()
    {
        var (reg, world, _, bad) = TwoChunks();
        var save = new WorldSaveService(_dir);
        var runner = new AutosaveRunner();

        for (int i = 0; i < 4; i++) runner.Run(world, save, reg, int.MaxValue);

        MakeGood(bad);
        var ok = runner.Run(world, save, reg, int.MaxValue);
        Assert.Empty(ok.Failed);
        Assert.False(bad.SaveDirty);

        MakeBad(bad);
        for (int i = 0; i < 4; i++)
        {
            var r = runner.Run(world, save, reg, int.MaxValue);
            Assert.Empty(r.GaveUp);
            Assert.Equal(new[] { bad.Pos }, r.Failed.ToArray());
        }
        Assert.Equal(0, runner.GaveUpCount);
    }

    // (3) 諦めた後も失敗したチャンクはダーティのまま残り、通常の定期保存では再試行されない。
    // 再試行されるのは終了時の全件保存（retryGaveUp）だけ
    [Fact]
    public void GivenUpChunk_StaysDirty_NotRetriedBySweeps_OnlyByExitSave()
    {
        var (reg, world, _, bad) = TwoChunks();
        var save = new WorldSaveService(_dir);
        var runner = new AutosaveRunner();
        for (int i = 0; i < 5; i++) runner.Run(world, save, reg, int.MaxValue);

        Assert.True(bad.SaveDirty);
        Assert.Contains(bad, world.LoadedChunks.Where(c => c.SaveDirty));

        // 通常の定期保存は試さない（失敗にも入らず、通知も出ない）
        var sweep = runner.Run(world, save, reg, int.MaxValue);
        Assert.Empty(sweep.Failed);
        Assert.Null(sweep.Message);
        Assert.True(bad.SaveDirty);

        // 終了時の全件保存は試す（失敗すれば Failed に入り、まだダーティ）
        var exit = runner.Run(world, save, reg, int.MaxValue, retryGaveUp: true);
        Assert.Equal(new[] { bad.Pos }, exit.Failed.ToArray());
        Assert.True(bad.SaveDirty);
    }
}
