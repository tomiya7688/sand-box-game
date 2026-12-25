using SandBox.Core;
using Xunit;

namespace Core.Tests;

/// <summary>#167: チャンク保存が失敗したら world.json を書かず、前の world.json を残す。</summary>
public class ChunkSaveFailureWorldInfoTests : IDisposable
{
    private readonly string _dir = Path.Combine(Path.GetTempPath(), "sbworldinfo_" + Guid.NewGuid().ToString("N"));
    private string WorldJson => Path.Combine(_dir, "world.json");

    public void Dispose()
    {
        if (Directory.Exists(_dir)) Directory.Delete(_dir, true);
    }

    [Fact]
    public void ChunkSaveFailed_WorldInfoNotWritten_PreviousWorldJsonKept()
    {
        Directory.CreateDirectory(_dir);
        Assert.True(WorldInfoStore.Save(WorldJson, new WorldInfo(1, 0, 0, 0, 100)).Ok);

        var reg = new BlockRegistry();
        var stone = reg.Register(new BlockDefinition("base:stone", true, new Color32(128, 128, 128)));
        reg.Register(new BlockDefinition("base:dirt", true, new Color32(134, 96, 67)));
        reg.Register(new BlockDefinition("base:grass", true, new Color32(0, 200, 0)));
        var world = new World(reg);
        var save = new WorldSaveService(_dir, s =>
        {
            if (((FileStream)s).Name.Contains("chunk_0_0")) throw new IOException("injected");
        });
        var mgr = new ChunkManager(world, new FlatTerrainGenerator(reg, 8), seed: 1, loadRadius: 1,
            save: save, registry: reg);
        mgr.Update(new ChunkPos(0, 0), 100);
        world.SetBlock(new WorldPos(3, 20, 4), stone);

        var runner = new AutosaveRunner();
        var chunks = runner.Run(world, save, reg, int.MaxValue);
        Assert.Contains(new ChunkPos(0, 0), chunks.Failed);

        // 新しい状態（tick 200）の world.json は書かれず、失敗を返す
        var gate = WorldInfoStore.SaveAfterChunks(WorldJson, new WorldInfo(1, 0, 0, 0, 200), chunks, runner.GaveUpCount);
        Assert.False(gate.Ok);
        Assert.Equal(new WorldInfo(1, 0, 0, 0, 100), WorldInfoStore.Load(WorldJson).Info);
    }

    [Fact]
    public void AllChunksSaved_WorldInfoIsWritten()
    {
        Directory.CreateDirectory(_dir);
        var reg = new BlockRegistry();
        var stone = reg.Register(new BlockDefinition("base:stone", true, new Color32(128, 128, 128)));
        reg.Register(new BlockDefinition("base:dirt", true, new Color32(134, 96, 67)));
        reg.Register(new BlockDefinition("base:grass", true, new Color32(0, 200, 0)));
        var world = new World(reg);
        var save = new WorldSaveService(_dir);
        var mgr = new ChunkManager(world, new FlatTerrainGenerator(reg, 8), seed: 1, loadRadius: 1,
            save: save, registry: reg);
        mgr.Update(new ChunkPos(0, 0), 100);
        world.SetBlock(new WorldPos(3, 20, 4), stone);

        var runner = new AutosaveRunner();
        var chunks = runner.Run(world, save, reg, int.MaxValue);
        Assert.Empty(chunks.Failed);

        var gate = WorldInfoStore.SaveAfterChunks(WorldJson, new WorldInfo(1, 0, 0, 0, 200), chunks, runner.GaveUpCount);
        Assert.True(gate.Ok);
        Assert.Equal(new WorldInfo(1, 0, 0, 0, 200), WorldInfoStore.Load(WorldJson).Info);
    }
}
