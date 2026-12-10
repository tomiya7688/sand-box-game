using SandBox.Core;
using Xunit;

namespace Core.Tests;

public class ChunkManagerTests
{
    private static (BlockRegistry reg, World world) Setup()
    {
        var reg = new BlockRegistry();
        reg.Register(new BlockDefinition("base:stone", true, new Color32(128, 128, 128)));
        reg.Register(new BlockDefinition("base:grass", true, new Color32(0, 200, 0)));
        return (reg, new World(reg));
    }

    [Fact]
    public void Update_LoadsChunksWithinRadius()
    {
        var (reg, world) = Setup();
        var mgr = new ChunkManager(world, new FlatTerrainGenerator(reg, 60), seed: 1, loadRadius: 2);
        mgr.Update(new ChunkPos(0, 0), maxGeneratePerFrame: 100);
        Assert.NotNull(world.GetChunk(new ChunkPos(2, 2)));
        Assert.Null(world.GetChunk(new ChunkPos(3, 0)));
    }

    [Fact]
    public void Update_RespectsPerFrameBudget()
    {
        var (reg, world) = Setup();
        var mgr = new ChunkManager(world, new FlatTerrainGenerator(reg, 60), seed: 1, loadRadius: 2);
        mgr.Update(new ChunkPos(0, 0), maxGeneratePerFrame: 3);
        Assert.Equal(3, world.LoadedChunks.Count());
    }

    [Fact]
    public void Update_GeneratesNearestFirst()
    {
        var (reg, world) = Setup();
        var mgr = new ChunkManager(world, new FlatTerrainGenerator(reg, 60), seed: 1, loadRadius: 3);
        mgr.Update(new ChunkPos(0, 0), maxGeneratePerFrame: 1);
        Assert.NotNull(world.GetChunk(new ChunkPos(0, 0)));
    }

    [Fact]
    public void Update_UnloadsChunksOutsideRadius_AndFiresOnUnloadingBeforeRemoval()
    {
        var (reg, world) = Setup();
        var mgr = new ChunkManager(world, new FlatTerrainGenerator(reg, 60), seed: 1, loadRadius: 1);
        mgr.Update(new ChunkPos(0, 0), 100);
        var unloaded = new List<ChunkPos>();
        bool stillLoadedAtEvent = true;
        mgr.OnUnloading += c =>
        {
            unloaded.Add(c.Pos);
            stillLoadedAtEvent &= world.GetChunk(c.Pos) is not null;
        };
        mgr.Update(new ChunkPos(5, 0), 0);
        Assert.Null(world.GetChunk(new ChunkPos(0, 0)));
        Assert.Equal(9, unloaded.Count);
        Assert.True(stillLoadedAtEvent);
    }

    [Fact]
    public void Generator_IsDeterministic()
    {
        var (reg, _) = Setup();
        var gen = new FlatTerrainGenerator(reg, 60);
        var a = gen.Generate(new ChunkPos(4, -2), 1);
        var b = gen.Generate(new ChunkPos(4, -2), 1);
        Assert.Equal(a.Get(3, 60, 3), b.Get(3, 60, 3));
        Assert.Equal(reg.IdOf("base:grass"), a.Get(3, 60, 3));
        Assert.Equal(reg.IdOf("base:stone"), a.Get(3, 59, 3));
        Assert.Equal(0, a.Get(3, 61, 3));
    }
}
