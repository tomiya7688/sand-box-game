using SandBox.Core;
using Xunit;

namespace Core.Tests;

/// <summary>
/// AutosaveRunner.Run の境界条件（ダーティ0件、巡回の折り返し、失敗回数のリセット、諦めた後の扱い）。
/// </summary>
public class AutosaveSweepEdgeTests : IDisposable
{
    private readonly string _dir = Path.Combine(Path.GetTempPath(), "autosave_sweep_" + Guid.NewGuid().ToString("N"));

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

    // 保存で必ず失敗するチャンクにする（状態名が上限を超える）
    private static void Break(Chunk c) =>
        c.SetBehaviorState(0, 0, 0, new BlockBehaviorState(new string('a', BehaviorDefinition.MaxStateNameBytes + 1), 0, false, 0));

    // 保存に成功する状態に戻す
    private static void Fix(Chunk c) =>
        c.SetBehaviorState(0, 0, 0, new BlockBehaviorState("ok", 0, false, 0));

    [Fact]
    public void SweepWithZeroDirtyChunks_DoesNothingAndDoesNotThrow()
    {
        var reg = NewRegistry();
        var world = new World(reg);
        var clean = new Chunk(new ChunkPos(0, 0)) { SaveDirty = false };
        world.AddChunk(clean);
        var runner = new AutosaveRunner();

        // チャンクが無い場合と、全部きれいな場合のどちらも例外にならず、何もしない
        var empty = new World(reg);
        var emptyResult = runner.Run(empty, new WorldSaveService(_dir), reg, maxChunks: 16);
        Assert.Empty(emptyResult.Failed);
        Assert.Empty(emptyResult.GaveUp);
        Assert.Empty(emptyResult.Warnings);
        Assert.Null(emptyResult.Message);

        var cleanResult = runner.Run(world, new WorldSaveService(_dir), reg, maxChunks: 16);
        Assert.Empty(cleanResult.Failed);
        Assert.Empty(cleanResult.GaveUp);
        Assert.Empty(cleanResult.Warnings);
        Assert.Null(cleanResult.Message);
        Assert.False(clean.SaveDirty);
    }

    [Fact]
    public void CursorWraps_AndEverySweepVisitsEveryDirtyChunk_WhenMoreThan16()
    {
        var reg = NewRegistry();
        var world = new World(reg);
        const int total = 20;
        var positions = new List<ChunkPos>();
        for (int i = 0; i < total; i++)
        {
            var p = new ChunkPos(i, 0);
            positions.Add(p);
            world.AddChunk(new Chunk(p) { SaveDirty = true });
        }
        var save = new WorldSaveService(_dir);
        var runner = new AutosaveRunner();

        // 1回目: 先頭から16件（0〜15）を保存し、残り4件（16〜19）は dirty のまま
        var first = runner.Run(world, save, reg, maxChunks: 16);
        Assert.Empty(first.Failed);
        Assert.Equal(4, world.LoadedChunks.Count(c => c.SaveDirty));

        // 2回目: 残り4件（16〜19）を保存し切り、全チャンクが clean になること
        var second = runner.Run(world, save, reg, maxChunks: 16);
        Assert.Empty(second.Failed);
        Assert.All(world.LoadedChunks, c => Assert.False(c.SaveDirty));

        // 折り返しの確認: 全チャンクを毎回 dirty に戻す場合、次の巡回は先頭へ戻って全件を回す
        var world2 = new World(reg);
        for (int i = 0; i < total; i++) world2.AddChunk(new Chunk(positions[i]) { SaveDirty = true });
        var save2 = new WorldSaveService(Path.Combine(_dir, "wrap"));
        var savedCount = positions.ToDictionary(p => p, _ => 0);
        var sweepSets = new List<HashSet<ChunkPos>>();
        for (int round = 1; round <= 3; round++)
        {
            var dirtyBefore = world2.LoadedChunks.Where(c => c.SaveDirty).Select(c => c.Pos).ToHashSet();
            var result = runner.Run(world2, save2, reg, maxChunks: 16);
            Assert.Empty(result.Failed);

            var savedThisRound = dirtyBefore.Where(p => !world2.GetChunk(p)!.SaveDirty).ToHashSet();
            Assert.Equal(16, savedThisRound.Count);
            sweepSets.Add(savedThisRound);
            foreach (var p in savedThisRound)
            {
                savedCount[p]++;
                // 保存されたチャンクはすぐにまた dirty になる（待機中の挙動を模す）
                world2.GetChunk(p)!.SaveDirty = true;
            }
        }

        // 2回目の巡回は 0 側へ折り返すので、先頭のチャンク（0）を含む
        Assert.Contains(positions[0], sweepSets[1]);
        // 3回の巡回で全チャンクが少なくとも1回は保存される
        var never = positions.Where(p => savedCount[p] == 0).ToList();
        Assert.True(never.Count == 0,
            $"3 回の定期保存で一度も保存されなかったチャンクが {never.Count} 件ある（例: {never.FirstOrDefault()}）");
    }

    [Fact]
    public void ChunkThatSucceedsAfterFourFailures_IsSaved_AndFailureCountResets()
    {
        var reg = NewRegistry();
        var world = new World(reg);
        var bad = new Chunk(new ChunkPos(0, 0));
        world.AddChunk(bad);
        bad.SaveDirty = true;
        Break(bad);
        var save = new WorldSaveService(_dir);
        var runner = new AutosaveRunner();

        // 4回連続で失敗する（まだ諦めない）
        for (int i = 1; i <= 4; i++)
        {
            var r = runner.Run(world, save, reg, int.MaxValue);
            Assert.Equal(new[] { bad.Pos }, r.Failed.ToArray());
            Assert.Empty(r.GaveUp);
        }

        // 5回目に成功する: 保存され、dirty が消える
        Fix(bad);
        bad.SaveDirty = true;
        var saved = runner.Run(world, save, reg, int.MaxValue);
        Assert.Empty(saved.Failed);
        Assert.Empty(saved.GaveUp);
        Assert.False(bad.SaveDirty);

        // 回数がリセットされていれば、再び壊れても次の4回は諦めず、5回目で初めて諦める
        Break(bad);
        bad.SaveDirty = true;
        for (int i = 1; i <= 4; i++)
        {
            var r = runner.Run(world, save, reg, int.MaxValue);
            Assert.Equal(new[] { bad.Pos }, r.Failed.ToArray());
            Assert.Empty(r.GaveUp);
        }
        var fifth = runner.Run(world, save, reg, int.MaxValue);
        Assert.Equal(new[] { bad.Pos }, fifth.GaveUp.ToArray());
    }

    [Fact]
    public void ChunkThatFailsFiveTimes_IsNotRetriedByLaterSweeps()
    {
        var reg = NewRegistry();
        var world = new World(reg);
        var bad = new Chunk(new ChunkPos(0, 0));
        world.AddChunk(bad);
        bad.SaveDirty = true;
        Break(bad);
        var save = new WorldSaveService(_dir);
        var runner = new AutosaveRunner();

        for (int i = 0; i < 5; i++) runner.Run(world, save, reg, int.MaxValue);
        Assert.Equal(1, runner.GaveUpCount);

        // 現状の挙動（仕様として正しいかは未定。ここでは固定しているだけで、正しさを主張しない）:
        // 上限に達したチャンクは、以後の定期保存（retryGaveUp = false）では試されず、失敗にも入らない。
        // ダーティなまま残る。
        for (int i = 0; i < 3; i++)
        {
            var later = runner.Run(world, save, reg, int.MaxValue);
            Assert.Empty(later.Failed);
            Assert.Empty(later.GaveUp);
            Assert.Null(later.Message);
        }
        Assert.True(bad.SaveDirty);
        Assert.Equal(1, runner.GaveUpCount);
    }
}
