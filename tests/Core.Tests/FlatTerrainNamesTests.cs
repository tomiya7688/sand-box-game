using SandBox.Core;
using Xunit;

namespace Core.Tests;

/// <summary>#530: 平らな地形の石・土・草の ID は C# に書かず、worldgen の surface 節（mod の定義）から受け取る。</summary>
public class FlatTerrainNamesTests
{
    private static readonly SurfaceBlockNames BaseNames = new("base:stone", "base:dirt", "base:grass");

    // 名前を変えた mod の定義（C# の既定名とは違う）を登録し、その名前で同じ層になることを確かめる
    private static BlockRegistry OtherModRegistry(out ushort rock, out ushort soil, out ushort turf)
    {
        var reg = new BlockRegistry();
        rock = reg.Register(new BlockDefinition("x:rock", true, new Color32(100, 100, 100)));
        soil = reg.Register(new BlockDefinition("x:soil", true, new Color32(120, 80, 50)));
        turf = reg.Register(new BlockDefinition("x:turf", true, new Color32(0, 180, 0)));
        return reg;
    }

    [Fact]
    public void GivenNames_UsesThoseBlocks_WithSameLayers()
    {
        var reg = OtherModRegistry(out var rock, out var soil, out var turf);
        var names = new SurfaceBlockNames("x:rock", "x:soil", "x:turf");

        var chunk = new FlatTerrainGenerator(reg, 8, names).Generate(new ChunkPos(0, 0), 1);

        Assert.Equal(rock, chunk.Get(3, 0, 3));
        Assert.Equal(rock, chunk.Get(3, 4, 3));
        Assert.Equal(soil, chunk.Get(3, 5, 3));
        Assert.Equal(soil, chunk.Get(3, 7, 3));
        Assert.Equal(turf, chunk.Get(3, 8, 3));
        Assert.Equal(0, chunk.Get(3, 9, 3));
    }

    [Fact]
    public void GivenNames_MissingFromRegistry_TryCreateFailsNamingTheBlock()
    {
        var reg = OtherModRegistry(out _, out _, out _);
        var names = new SurfaceBlockNames("x:rock", "x:soil", "base:grass");
        var report = new LoadReport();

        var ok = FlatTerrainGenerator.TryCreate(reg, 8, names, null, report, out var gen);

        Assert.False(ok);
        Assert.Null(gen);
        Assert.Contains(report.Warnings, w => w.Contains("base:grass"));
    }

    [Fact]
    public void NoSurfaceNode_TryCreateFailsWithAWarning()
    {
        var reg = OtherModRegistry(out _, out _, out _);
        var report = new LoadReport();

        var ok = FlatTerrainGenerator.TryCreate(reg, 8, null, null, report, out var gen);

        Assert.False(ok);
        Assert.Null(gen);
        Assert.Contains(report.Warnings, w => w.Contains("surface"));
    }

    [Fact]
    public void RealWorldGenSurface_ProducesTheSameLayersAsBefore()
    {
        var (blocks, behaviors, root) = StructureTestKit.LoadRealMods();
        var report = new LoadReport();
        var loader = new ModLoader(blocks, new ItemRegistry(), report, behaviors, new AnimationRegistry());
        loader.LoadMods(root);
        Assert.True(loader.WorldGen.TryGet(TerrainOneBuilder.WorldGenId, out var wg));

        var ok = FlatTerrainGenerator.TryCreate(blocks, 8, wg.Surface, wg.FlatSubstitutes, new LoadReport(), out var gen);
        Assert.True(ok);

        var chunk = gen!.Generate(new ChunkPos(0, 0), 1);
        Assert.Equal(blocks.IdOf("base:stone"), chunk.Get(3, 4, 3));
        Assert.Equal(blocks.IdOf("base:dirt"), chunk.Get(3, 5, 3));
        Assert.Equal(blocks.IdOf("base:grass"), chunk.Get(3, 8, 3));
    }
}
