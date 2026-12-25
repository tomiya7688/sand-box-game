using SandBox.Core;
using Xunit;

namespace Core.Tests;

/// <summary>
/// #327 の残り: 実際の定期保存（Main が使う AutosaveRunner.Run）は、先頭から上限件数しか保存しない。
/// 毎回 dirty に戻る（動く砂など）チャンクが上限以上あると、後ろのチャンクが保存されず飢える。
/// </summary>
public class AutosaveRunnerStarvationTests : IDisposable
{
    private readonly string _dir = Path.Combine(Path.GetTempPath(), "autosave_starve_" + Guid.NewGuid().ToString("N"));

    public void Dispose()
    {
        if (Directory.Exists(_dir)) Directory.Delete(_dir, true);
    }

    [Fact]
    public void PeriodicRun_With40AlwaysDirtyChunks_SavesEveryChunkWithin3Rounds()
    {
        var reg = new BlockRegistry();
        reg.Register(new BlockDefinition("base:stone", true, new Color32(128, 128, 128)));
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
        var runner = new AutosaveRunner();

        var savedCount = positions.ToDictionary(p => p, _ => 0);
        for (int round = 1; round <= 3; round++)
        {
            var dirtyBefore = world.LoadedChunks.Where(c => c.SaveDirty).Select(c => c.Pos).ToHashSet();
            var result = runner.Run(world, save, reg, maxChunks: 16);
            Assert.Empty(result.Failed);

            var savedThisRound = dirtyBefore.Where(p => !world.GetChunk(p)!.SaveDirty).ToList();
            Assert.Equal(16, savedThisRound.Count);
            foreach (var p in savedThisRound)
            {
                savedCount[p]++;
                // 待機中の挙動を模す: 保存されたチャンクはすぐにまた dirty になる
                world.GetChunk(p)!.SaveDirty = true;
            }
        }

        var never = positions.Where(p => savedCount[p] == 0).ToList();
        Assert.True(never.Count == 0,
            $"3 回の定期保存で一度も保存されなかったチャンクが {never.Count} 件ある（例: {never.FirstOrDefault()}）");
    }
}
