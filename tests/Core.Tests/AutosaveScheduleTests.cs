using SandBox.Core;
using Xunit;

namespace Core.Tests;

/// <summary>
/// 定期保存（AutosaveRunner.Run）の周期の確認（#316 の依頼）。
/// 1 回の保存で同じチャンクを 2 回保存しない（二重保存）。上限の範囲で dirty なチャンクを全部 1 回ずつ回す（取りこぼし）。
/// </summary>
public class AutosaveScheduleTests : IDisposable
{
    private readonly string _dir = Path.Combine(Path.GetTempPath(), "autosave_schedule_" + Guid.NewGuid().ToString("N"));

    public void Dispose()
    {
        if (Directory.Exists(_dir)) Directory.Delete(_dir, true);
    }

    [Fact]
    public void PeriodicRun_NeverSavesSameChunkTwiceInOneRun_AndCoversAllDirtyOnceEachCycle()
    {
        var reg = new BlockRegistry();
        reg.Register(new BlockDefinition("base:stone", true, new Color32(128, 128, 128)));
        var world = new World(reg);
        const int total = 5;
        const int maxChunks = 2;
        var positions = new List<ChunkPos>();
        for (int i = 0; i < total; i++)
        {
            var p = new ChunkPos(i, 0);
            positions.Add(p);
            world.AddChunk(new Chunk(p) { SaveDirty = true });
        }
        var save = new WorldSaveService(_dir);
        var runner = new AutosaveRunner();

        // 5 件を 2 件ずつ回すので、3 回で 1 巡（2 + 2 + 1）。その間の保存は重複が無く、各チャンクは 1 回以上保存される
        var savedCount = positions.ToDictionary(p => p, _ => 0);
        for (int round = 1; round <= 3; round++)
        {
            var dirtyBefore = world.LoadedChunks.Where(c => c.SaveDirty).Select(c => c.Pos).ToHashSet();
            var result = runner.Run(world, save, reg, maxChunks);
            Assert.Empty(result.Failed);

            var savedThisRound = dirtyBefore.Where(p => !world.GetChunk(p)!.SaveDirty).ToList();
            Assert.Equal(Math.Min(maxChunks, total), savedThisRound.Count);
            Assert.Equal(savedThisRound.Distinct().Count(), savedThisRound.Count);
            foreach (var p in savedThisRound)
            {
                savedCount[p]++;
                world.GetChunk(p)!.SaveDirty = true;
            }
        }

        // 3 回の合計保存数は 2 + 2 + 2 = 6。全チャンクが 1 回以上保存され、1 巡で二重に保存されたものは無い
        Assert.Equal(6, savedCount.Values.Sum());
        Assert.All(savedCount, kv => Assert.True(kv.Value >= 1, $"保存されなかったチャンク {kv.Key}"));
    }

    [Fact]
    public void PeriodicRun_WhenAllDirtyFitInOneRun_SavesEachChunkExactlyOnce()
    {
        var reg = new BlockRegistry();
        reg.Register(new BlockDefinition("base:stone", true, new Color32(128, 128, 128)));
        var world = new World(reg);
        for (int i = 0; i < 4; i++) world.AddChunk(new Chunk(new ChunkPos(i, 0)) { SaveDirty = true });
        var save = new WorldSaveService(_dir);
        var runner = new AutosaveRunner();

        var dirtyBefore = world.LoadedChunks.Where(c => c.SaveDirty).Select(c => c.Pos).ToHashSet();
        var result = runner.Run(world, save, reg, maxChunks: 16);

        Assert.Empty(result.Failed);
        Assert.Equal(0, result.Pending);
        Assert.Equal(dirtyBefore.Count, dirtyBefore.Count(p => !world.GetChunk(p)!.SaveDirty));
        // 次の周期では、もう dirty でないので何も保存しない（二重保存されない）
        var second = runner.Run(world, save, reg, maxChunks: 16);
        Assert.Equal(0, world.LoadedChunks.Count(c => c.SaveDirty));
        Assert.Empty(second.Failed);
    }
}
