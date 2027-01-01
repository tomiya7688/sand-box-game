using SandBox.Core;
using Xunit;

namespace Core.Tests;

/// <summary>
/// Issue #327: 定期保存（上限付き SaveDirtyChunks）が先頭からしか保存せず、
/// 常に dirty なチャンクが 17 件目以降を飢えさせる問題の回帰テスト。
/// </summary>
public class PeriodicSaveRotationTests : IDisposable
{
    private readonly string _dir = Path.Combine(Path.GetTempPath(), "sbrot_" + Guid.NewGuid().ToString("N"));

    public void Dispose()
    {
        if (Directory.Exists(_dir)) Directory.Delete(_dir, true);
    }

    [Fact]
    public void PeriodicSave_With40DirtyChunks_EventuallySavesAllWithin3Rounds()
    {
        var reg = new BlockRegistry();
        reg.Register(new BlockDefinition("base:stone", true, new Color32(128, 128, 128)));
        reg.Register(new BlockDefinition("base:dirt", true, new Color32(134, 96, 67)));
        reg.Register(new BlockDefinition("base:grass", true, new Color32(0, 200, 0)));
        var world = new World(reg);
        const int total = 40;
        var positions = new List<ChunkPos>();
        for (int i = 0; i < total; i++)
        {
            var p = new ChunkPos(i, 0);
            positions.Add(p);
            world.AddChunk(new Chunk(p) { SaveDirty = true });
        }
        var save = new WorldSaveService(_dir);
        var mgr = new ChunkManager(world, new FlatTerrainGenerator(reg, 8, FlatTestNames.Base), seed: 1, loadRadius: 0,
            save: save, registry: reg);

        // 毎ティック dirty になり続けるチャンク（待機中の挙動）を模す：保存されたものは直後にまた dirty にする
        var savedCount = positions.ToDictionary(p => p, _ => 0);
        for (int round = 1; round <= 3; round++)
        {
            var dirtyBefore = world.LoadedChunks.Where(c => c.SaveDirty).Select(c => c.Pos).ToHashSet();
            var failed = mgr.SaveDirtyChunks(save, reg, 16);
            Assert.Empty(failed);

            var savedThisRound = dirtyBefore.Where(p => !world.GetChunk(p)!.SaveDirty).ToList();
            Assert.Equal(16, savedThisRound.Count);
            foreach (var p in savedThisRound)
            {
                savedCount[p]++;
                world.GetChunk(p)!.SaveDirty = true;
            }
        }

        var never = positions.Where(p => savedCount[p] == 0).ToList();
        Assert.True(never.Count == 0,
            $"3 回の定期保存で一度も保存されなかったチャンクが {never.Count} 件ある（例: {never.FirstOrDefault()}）");
    }

    [Fact]
    public void PeriodicSave_NoChunkIsSavedAgainBeforeEveryDirtyChunkHasBeenSavedOnce()
    {
        // 仕様の「2 回連続で飛ばされない」は、40 件を 16 件ずつ保存する場合に成り立たない（32〜39 は 1,2 回目で飛ばされる）。
        // 代わりに、どのチャンクも 2 回目の保存は、全ての dirty チャンクが 1 回ずつ保存された後に限ることを確かめる。
        var reg = new BlockRegistry();
        reg.Register(new BlockDefinition("base:stone", true, new Color32(128, 128, 128)));
        reg.Register(new BlockDefinition("base:dirt", true, new Color32(134, 96, 67)));
        reg.Register(new BlockDefinition("base:grass", true, new Color32(0, 200, 0)));
        var world = new World(reg);
        const int total = 40;
        var positions = new List<ChunkPos>();
        for (int i = 0; i < total; i++)
        {
            var p = new ChunkPos(i, 0);
            positions.Add(p);
            world.AddChunk(new Chunk(p) { SaveDirty = true });
        }
        var save = new WorldSaveService(_dir);
        var mgr = new ChunkManager(world, new FlatTerrainGenerator(reg, 8, FlatTestNames.Base), seed: 1, loadRadius: 0,
            save: save, registry: reg);

        var savedCount = positions.ToDictionary(p => p, _ => 0);
        for (int round = 1; round <= 6; round++)
        {
            var dirtyBefore = world.LoadedChunks.Where(c => c.SaveDirty).Select(c => c.Pos).ToHashSet();
            mgr.SaveDirtyChunks(save, reg, 16);
            foreach (var p in dirtyBefore.Where(p => !world.GetChunk(p)!.SaveDirty))
            {
                savedCount[p]++;
                world.GetChunk(p)!.SaveDirty = true;
            }

            bool anyTwice = savedCount.Values.Any(n => n >= 2);
            bool allOnce = savedCount.Values.All(n => n >= 1);
            Assert.True(!anyTwice || allOnce,
                $"round {round}: 2 回保存されたチャンクがあるのに、まだ 1 回も保存されていないチャンクがある");
        }
    }
}
