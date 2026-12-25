using SandBox.Core;
using Xunit;

namespace Core.Tests;

/// <summary>
/// AutosaveRunner の境界条件: 保存数 0、保存数の上限 1、連続失敗の上限ちょうど（カスタム値 1 と 2）、
/// 上限に達する前の成功による回数のリセット。各テストは、コードが文書（summary）で約束していることを確かめる。
/// </summary>
public class AutosaveRunnerEdgeTests : IDisposable
{
    private readonly string _dir = Path.Combine(Path.GetTempPath(), "autosave_edge_" + Guid.NewGuid().ToString("N"));

    public void Dispose()
    {
        if (Directory.Exists(_dir)) Directory.Delete(_dir, true);
    }

    private static BlockRegistry NewRegistry()
    {
        var reg = new BlockRegistry();
        reg.Register(new BlockDefinition("base:stone", true, new Color32(128, 128, 128)));
        return reg;
    }

    // 保存で必ず失敗する状態（状態名が上限を超える）にして、ダーティにする
    private static void Break(Chunk c)
    {
        c.SetBehaviorState(0, 0, 0, new BlockBehaviorState(new string('a', BehaviorDefinition.MaxStateNameBytes + 1), 0, false, 0));
        c.SaveDirty = true;
    }

    // 保存に成功する状態にして、ダーティにする
    private static void Fix(Chunk c)
    {
        c.SetBehaviorState(0, 0, 0, new BlockBehaviorState("ok", 0, false, 0));
        c.SaveDirty = true;
    }

    // x 方向に並んだダーティなチャンクを作る（座標順は x の昇順になる）
    private static List<Chunk> DirtyRow(World world, int count)
    {
        var chunks = new List<Chunk>();
        for (int i = 0; i < count; i++)
        {
            var c = new Chunk(new ChunkPos(i, 0)) { SaveDirty = true };
            world.AddChunk(c);
            chunks.Add(c);
        }
        return chunks;
    }

    // ---- 保存数 0 ----

    [Fact]
    public void ZeroChunkCap_SavesNothing_AndLeavesEveryDirtyChunkDirty()
    {
        // 文書: maxChunks で1回の保存数を制限できる（残りは次回へ持ち越す）。0 件なら何も保存しない
        var reg = NewRegistry();
        var world = new World(reg);
        var chunks = DirtyRow(world, 3);
        var save = new WorldSaveService(_dir);

        var result = new AutosaveRunner().Run(world, save, reg, maxChunks: 0);

        Assert.Empty(result.Failed);
        Assert.Empty(result.GaveUp);
        Assert.Empty(result.Warnings);
        Assert.Null(result.Message);
        Assert.All(chunks, c => Assert.True(c.SaveDirty));

        // 持ち越した分は、次に上限があれば保存される
        var next = new AutosaveRunner().Run(world, save, reg, maxChunks: 16);
        Assert.Empty(next.Failed);
        Assert.All(chunks, c => Assert.False(c.SaveDirty));
    }

    [Fact]
    public void ZeroChunkCap_IsNotCountedAsFailures_SoLaterRealFailuresStartFromZero()
    {
        // 文書: 連続失敗は「保存に失敗した」回数。保存を試さなかった回は数えない
        var reg = NewRegistry();
        var world = new World(reg);
        var bad = new Chunk(new ChunkPos(0, 0));
        world.AddChunk(bad);
        Break(bad);
        var save = new WorldSaveService(_dir);
        var runner = new AutosaveRunner();

        for (int i = 0; i < 10; i++)
        {
            var skipped = runner.Run(world, save, reg, maxChunks: 0);
            Assert.Empty(skipped.Failed);
            Assert.Empty(skipped.GaveUp);
        }
        Assert.Equal(0, runner.GaveUpCount);

        // 本当の失敗は 4 回までは諦めない（0 回の保存は回数に入っていない）
        for (int i = 1; i <= 4; i++)
        {
            var r = runner.Run(world, save, reg, maxChunks: int.MaxValue);
            Assert.Equal(new[] { bad.Pos }, r.Failed.ToArray());
            Assert.Empty(r.GaveUp);
        }
        var fifth = runner.Run(world, save, reg, maxChunks: int.MaxValue);
        Assert.Equal(new[] { bad.Pos }, fifth.GaveUp.ToArray());
    }

    // ---- 保存数の上限 1 ----

    [Fact]
    public void CapOfOne_SavesExactlyOneChunkPerRun_AndVisitsEveryDirtyChunkBeforeRepeating()
    {
        // 文書: 残りは次回へ持ち越す。1 回に 1 件ずつ、座標順に巡回する
        var reg = NewRegistry();
        var world = new World(reg);
        var chunks = DirtyRow(world, 3);
        var save = new WorldSaveService(_dir);
        var runner = new AutosaveRunner();

        var order = new List<ChunkPos>();
        for (int run = 1; run <= 3; run++)
        {
            var before = world.LoadedChunks.Where(c => c.SaveDirty).Select(c => c.Pos).ToHashSet();
            var result = runner.Run(world, save, reg, maxChunks: 1);
            Assert.Empty(result.Failed);

            var savedNow = before.Where(p => !world.GetChunk(p)!.SaveDirty).ToList();
            Assert.Single(savedNow);
            order.Add(savedNow[0]);
        }

        // 3 回で 3 件とも 1 回ずつ保存され、重複しない
        Assert.Equal(3, order.Distinct().Count());
        Assert.All(chunks, c => Assert.False(c.SaveDirty));
    }

    [Fact]
    public void CapOfOne_WithAFailingChunk_DoesNotStarveTheGoodChunk()
    {
        // 文書: 巡回は前回の次から続く（先頭だけだと後ろが飢える）。cap 1 でも失敗したチャンクの次の正常なチャンクを保存する
        var reg = NewRegistry();
        var world = new World(reg);
        var bad = new Chunk(new ChunkPos(0, 0));
        var good = new Chunk(new ChunkPos(1, 0));
        world.AddChunk(bad);
        world.AddChunk(good);
        Break(bad);
        good.SaveDirty = true;
        var save = new WorldSaveService(_dir);
        var runner = new AutosaveRunner();

        // 1 回目: bad を試して失敗する（cap 1 なので good は次回）
        var first = runner.Run(world, save, reg, maxChunks: 1);
        Assert.Equal(new[] { bad.Pos }, first.Failed.ToArray());
        Assert.True(good.SaveDirty);

        // 2 回目: 巡回で good に進み、保存できる
        var second = runner.Run(world, save, reg, maxChunks: 1);
        Assert.Empty(second.Failed);
        Assert.False(good.SaveDirty);
        Assert.True(bad.SaveDirty);

        // 失敗の回数は 1 のまま（2 回目は bad を試していない）
        Assert.Equal(0, runner.GaveUpCount);
    }

    // ---- 連続失敗の上限ちょうど（カスタム値） ----

    [Fact]
    public void FailureLimitOfOne_GivesUpOnTheFirstFailure()
    {
        // 文書: 上限（既定 5 回）に達したら諦める。最小の上限 1 なら、1 回目の失敗で諦める
        var reg = NewRegistry();
        var world = new World(reg);
        var bad = new Chunk(new ChunkPos(0, 0));
        world.AddChunk(bad);
        Break(bad);
        var save = new WorldSaveService(_dir);
        var runner = new AutosaveRunner(maxConsecutiveFailures: 1);

        var first = runner.Run(world, save, reg, int.MaxValue);
        Assert.Equal(new[] { bad.Pos }, first.Failed.ToArray());
        Assert.Equal(new[] { bad.Pos }, first.GaveUp.ToArray());
        Assert.Contains("1 回続けて失敗", first.Message);
        Assert.Equal(1, runner.GaveUpCount);

        // 以後は試さない
        var second = runner.Run(world, save, reg, int.MaxValue);
        Assert.Empty(second.Failed);
        Assert.Null(second.Message);
    }

    [Fact]
    public void FailureLimitOfTwo_GivesUpExactlyOnTheSecondFailure_NotTheFirst()
    {
        // 文書: 上限に達した回（ちょうど上限の回数目）で諦める。その 1 回前では諦めない
        var reg = NewRegistry();
        var world = new World(reg);
        var bad = new Chunk(new ChunkPos(0, 0));
        world.AddChunk(bad);
        Break(bad);
        var save = new WorldSaveService(_dir);
        var runner = new AutosaveRunner(maxConsecutiveFailures: 2);

        var first = runner.Run(world, save, reg, int.MaxValue);
        Assert.Equal(new[] { bad.Pos }, first.Failed.ToArray());
        Assert.Empty(first.GaveUp);
        Assert.DoesNotContain("諦め", first.Message);
        Assert.Equal(0, runner.GaveUpCount);

        var second = runner.Run(world, save, reg, int.MaxValue);
        Assert.Equal(new[] { bad.Pos }, second.GaveUp.ToArray());
        Assert.Contains("2 回続けて失敗", second.Message);
        Assert.Equal(1, runner.GaveUpCount);
    }

    [Fact]
    public void FailureLimitOfTwo_SuccessBetweenFailures_ResetsTheCount()
    {
        // 文書: 保存に成功すると、そのチャンクの回数はリセットされる（上限より前に成功すれば諦めない）
        var reg = NewRegistry();
        var world = new World(reg);
        var bad = new Chunk(new ChunkPos(0, 0));
        world.AddChunk(bad);
        Break(bad);
        var save = new WorldSaveService(_dir);
        var runner = new AutosaveRunner(maxConsecutiveFailures: 2);

        var fail1 = runner.Run(world, save, reg, int.MaxValue);
        Assert.Empty(fail1.GaveUp);

        Fix(bad);
        var ok = runner.Run(world, save, reg, int.MaxValue);
        Assert.Empty(ok.Failed);
        Assert.False(bad.SaveDirty);

        // リセットされているので、次の 1 回失敗は、まだ諦めない（上限 2 回目ではない）
        Break(bad);
        var fail2 = runner.Run(world, save, reg, int.MaxValue);
        Assert.Equal(new[] { bad.Pos }, fail2.Failed.ToArray());
        Assert.Empty(fail2.GaveUp);
        Assert.Equal(0, runner.GaveUpCount);
    }

    [Fact]
    public void ConstructorRejectsLimitBelowOne()
    {
        // 文書上の約束ではないが、コードが 1 未満を拒否することを確かめる（上限 0 では即諦めの意味になるため）
        Assert.Throws<ArgumentOutOfRangeException>(() => new AutosaveRunner(maxConsecutiveFailures: 0));
        Assert.Throws<ArgumentOutOfRangeException>(() => new AutosaveRunner(maxConsecutiveFailures: -1));
    }
}
