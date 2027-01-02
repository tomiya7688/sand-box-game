using SandBox.Core;
using Xunit;

namespace Core.Tests;

public class ChunkManagerTests
{
    private static (BlockRegistry reg, World world) Setup()
    {
        var reg = new BlockRegistry();
        reg.Register(new BlockDefinition("base:stone", true, new Color32(128, 128, 128)));
        reg.Register(new BlockDefinition("base:dirt", true, new Color32(134, 96, 67)));
        reg.Register(new BlockDefinition("base:grass", true, new Color32(0, 200, 0)));
        return (reg, new World(reg));
    }

    [Fact]
    public void Update_LoadsChunksWithinRadius()
    {
        var (reg, world) = Setup();
        var mgr = new ChunkManager(world, new FlatTerrainGenerator(reg, 60, FlatTestNames.Base), seed: 1, loadRadius: 2);
        mgr.Update(new ChunkPos(0, 0), maxGeneratePerFrame: 100);
        Assert.NotNull(world.GetChunk(new ChunkPos(2, 2)));
        Assert.Null(world.GetChunk(new ChunkPos(3, 0)));
    }

    [Fact]
    public void Update_RespectsPerFrameBudget()
    {
        var (reg, world) = Setup();
        var mgr = new ChunkManager(world, new FlatTerrainGenerator(reg, 60, FlatTestNames.Base), seed: 1, loadRadius: 2);
        mgr.Update(new ChunkPos(0, 0), maxGeneratePerFrame: 3);
        Assert.Equal(3, world.LoadedChunks.Count());
    }

    [Fact]
    public void Update_GeneratesNearestFirst()
    {
        var (reg, world) = Setup();
        var mgr = new ChunkManager(world, new FlatTerrainGenerator(reg, 60, FlatTestNames.Base), seed: 1, loadRadius: 3);
        mgr.Update(new ChunkPos(0, 0), maxGeneratePerFrame: 1);
        Assert.NotNull(world.GetChunk(new ChunkPos(0, 0)));
    }

    [Fact]
    public void Update_UnloadsChunksOutsideRadius_AndFiresOnUnloadingBeforeRemoval()
    {
        var (reg, world) = Setup();
        var mgr = new ChunkManager(world, new FlatTerrainGenerator(reg, 60, FlatTestNames.Base), seed: 1, loadRadius: 1);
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
    public void LoadRadius_Shrink_UnloadsFarChunksOnNextUpdate()
    {
        var (reg, world) = Setup();
        var mgr = new ChunkManager(world, new FlatTerrainGenerator(reg, 60, FlatTestNames.Base), seed: 1, loadRadius: 3);
        mgr.Update(new ChunkPos(0, 0), 100);
        Assert.NotNull(world.GetChunk(new ChunkPos(3, 0)));
        mgr.LoadRadius = 2;
        mgr.Update(new ChunkPos(0, 0), 0);
        Assert.Null(world.GetChunk(new ChunkPos(3, 0)));
        Assert.NotNull(world.GetChunk(new ChunkPos(2, 0)));
    }

    [Fact]
    public void LoadRadius_Grow_LoadsMoreOnNextUpdate()
    {
        var (reg, world) = Setup();
        var mgr = new ChunkManager(world, new FlatTerrainGenerator(reg, 60, FlatTestNames.Base), seed: 1, loadRadius: 1);
        mgr.Update(new ChunkPos(0, 0), 100);
        Assert.Null(world.GetChunk(new ChunkPos(2, 0)));
        mgr.LoadRadius = 2;
        Assert.Equal(2, mgr.LoadRadius);
        mgr.Update(new ChunkPos(0, 0), 100);
        Assert.NotNull(world.GetChunk(new ChunkPos(2, 0)));
    }

    [Fact]
    public void LoadRadius_Negative_Throws()
    {
        var (reg, world) = Setup();
        var mgr = new ChunkManager(world, new FlatTerrainGenerator(reg, 60, FlatTestNames.Base), seed: 1, loadRadius: 2);
        Assert.Throws<ArgumentOutOfRangeException>(() => mgr.LoadRadius = -1);
        Assert.Equal(2, mgr.LoadRadius);
    }

    [Fact]
    public void LoadRadius_DefaultIsEight()
    {
        var (reg, world) = Setup();
        var mgr = new ChunkManager(world, new FlatTerrainGenerator(reg, 60, FlatTestNames.Base), seed: 1);
        Assert.Equal(8, mgr.LoadRadius);
        mgr.Update(new ChunkPos(0, 0), 1000);
        Assert.NotNull(world.GetChunk(new ChunkPos(8, 0)));
        Assert.Null(world.GetChunk(new ChunkPos(9, 0)));
    }

    [Fact]
    public void Generator_IsDeterministic()
    {
        var (reg, _) = Setup();
        var gen = new FlatTerrainGenerator(reg, 60, FlatTestNames.Base);
        var a = gen.Generate(new ChunkPos(4, -2), 1);
        var b = gen.Generate(new ChunkPos(4, -2), 1);
        Assert.Equal(a.Get(3, 60, 3), b.Get(3, 60, 3));
        Assert.Equal(reg.IdOf("base:grass"), a.Get(3, 60, 3));
        // SurfaceY=60 なら土は y=57〜59（Issue #63）
        Assert.Equal(reg.IdOf("base:dirt"), a.Get(3, 59, 3));
        Assert.Equal(reg.IdOf("base:stone"), a.Get(3, 56, 3));
        Assert.Equal(0, a.Get(3, 61, 3));
    }

    [Fact]
    public void Generator_UsesIdsFromRegistry_NotHardcodedOnes()
    {
        var reg = new BlockRegistry();
        reg.Register(new BlockDefinition("other:filler", true, new Color32(1, 1, 1)));
        var grass = reg.Register(new BlockDefinition("base:grass", true, new Color32(0, 200, 0)));
        var stone = reg.Register(new BlockDefinition("base:stone", true, new Color32(128, 128, 128)));
        var dirt = reg.Register(new BlockDefinition("base:dirt", true, new Color32(134, 96, 67)));
        var chunk = new FlatTerrainGenerator(reg, 10, FlatTestNames.Base).Generate(new ChunkPos(0, 0), 1);
        Assert.Equal(grass, chunk.Get(0, 10, 0));
        Assert.Equal(dirt, chunk.Get(0, 9, 0));
        Assert.Equal(stone, chunk.Get(0, 4, 0));
        Assert.Equal(5, reg.Count); // air, filler, grass, stone, dirt のみ。生成器は登録しない
    }

    [Fact]
    public void IsAreaReady_FalseUntilAllChunksInRadiusAreLoadedAndMeshed()
    {
        // #228: 起動の警告を消す時期（操作できる状態）。半径内が全部読み込まれ、メッシュも作り終えたら true
        var (reg, world) = Setup();
        var mgr = new ChunkManager(world, new FlatTerrainGenerator(reg, 60, FlatTestNames.Base), seed: 1, loadRadius: 2);
        Assert.False(mgr.IsAreaReady(new ChunkPos(0, 0)));
        mgr.Update(new ChunkPos(0, 0), maxGeneratePerFrame: 1);
        Assert.False(mgr.IsAreaReady(new ChunkPos(0, 0)));
        mgr.Update(new ChunkPos(0, 0), maxGeneratePerFrame: 100);
        Assert.False(mgr.IsAreaReady(new ChunkPos(0, 0))); // 生成直後はメッシュが未作成（MeshDirty）
        foreach (var c in world.LoadedChunks) c.MeshDirty = false;
        Assert.True(mgr.IsAreaReady(new ChunkPos(0, 0)));
    }
}
