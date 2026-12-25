using SandBox.Core;
using Xunit;

namespace Core.Tests;

// terrain-1 の設定を、読み込んだ定義（バイオーム・worldgen・鉱石）とブロック ID から作る。
public class TerrainOneBuilderTests
{
    private static BlockRegistry Blocks(out Dictionary<string, ushort> ids)
    {
        var reg = new BlockRegistry();
        ids = new Dictionary<string, ushort>(StringComparer.Ordinal);
        foreach (var name in new[] { "base:stone", "base:dirt", "base:grass", "base:water", "base:sand",
                     "base:copper_ore", "base:gold_ore", "base:iron_ore" })
        {
            ids[name] = reg.Register(new BlockDefinition(name, true, new Color32(10, 20, 30)));
        }
        return reg;
    }

    private static BiomeRegistry PlainsOnly()
    {
        var biomes = new BiomeRegistry();
        biomes.Register(new BiomeDefinition("base:plains", 0.0, 0.0, 64, 8, "base:grass", "base:dirt", 3, Array.Empty<string>()));
        return biomes;
    }

    private static WorldGenRegistry WorldGenDefault()
    {
        var wg = new WorldGenRegistry();
        wg.Register(new WorldGenDefinition("base:default", "base:stone", "base:water", "base:sand", 60, 32, 0));
        return wg;
    }

    private static OreRegistry Ores(params string[] order)
    {
        var all = new Dictionary<string, OreDefinition>(StringComparer.Ordinal)
        {
            ["base:copper"] = new("base:copper", "base:copper_ore", 20, 55, 10, 6),
            ["base:gold"] = new("base:gold", "base:gold_ore", 5, 30, 2, 4),
            ["base:iron"] = new("base:iron", "base:iron_ore", 5, 50, 8, 6),
        };
        var reg = new OreRegistry();
        foreach (var id in order) reg.Register(all[id]);
        return reg;
    }

    [Fact]
    public void BuildsPlainsSettingsWithDesignValuesAndOreOrderById()
    {
        var blocks = Blocks(out var ids);
        // 登録順を逆にしても、鉱石の順は ID の序数順（銅・金・鉄）になる
        var settings = TerrainOneBuilder.Build(blocks, PlainsOnly(), WorldGenDefault(),
            Ores("base:iron", "base:gold", "base:copper"), new List<string>());

        Assert.Equal(ids["base:stone"], settings.Stone);
        Assert.Equal(ids["base:dirt"], settings.Dirt);
        Assert.Equal(ids["base:grass"], settings.Grass);
        Assert.Equal(ids["base:water"], settings.Water);
        Assert.Equal(ids["base:sand"], settings.Sand);
        Assert.Equal(64, settings.BaseHeight);
        Assert.Equal(8, settings.Amplitude);
        Assert.Equal(32, settings.NoiseCell);
        Assert.Equal(60, settings.SeaLevel);
        Assert.Equal(3, settings.FillerDepth);
        Assert.Equal(0, settings.ShoreBand);

        Assert.Equal(3, settings.Ores.Count);
        AssertOre(settings.Ores[0], ids["base:copper_ore"], 20, 55, 10, 6);
        AssertOre(settings.Ores[1], ids["base:gold_ore"], 5, 30, 2, 4);
        AssertOre(settings.Ores[2], ids["base:iron_ore"], 5, 50, 8, 6);
    }

    private static void AssertOre(TerrainOre o, ushort block, int minY, int maxY, int attempts, int size)
    {
        Assert.Equal(block, o.Block);
        Assert.Equal(minY, o.MinY);
        Assert.Equal(maxY, o.MaxY);
        Assert.Equal(attempts, o.Attempts);
        Assert.Equal(size, o.Size);
    }

    [Fact]
    public void BuiltSettingsGenerateWithoutThrowing()
    {
        var blocks = Blocks(out _);
        var settings = TerrainOneBuilder.Build(blocks, PlainsOnly(), WorldGenDefault(),
            Ores("base:copper", "base:gold", "base:iron"), new List<string>());
        var chunk = new TerrainOneGenerator(settings).Generate(new ChunkPos(0, 0), 1234);
        Assert.Equal(settings.Stone, chunk.Get(0, 0, 0));
    }

    [Fact]
    public void MissingBiomeThrowsExplicitly()
    {
        var blocks = Blocks(out _);
        Assert.Throws<InvalidOperationException>(() => TerrainOneBuilder.Build(
            blocks, new BiomeRegistry(), WorldGenDefault(), Ores(), new List<string>()));
    }

    [Fact]
    public void MissingWorldGenThrowsExplicitly()
    {
        var blocks = Blocks(out _);
        Assert.Throws<InvalidOperationException>(() => TerrainOneBuilder.Build(
            blocks, PlainsOnly(), new WorldGenRegistry(), Ores(), new List<string>()));
    }

    [Fact]
    public void MissingRequiredBlockThrowsExplicitly()
    {
        var reg = new BlockRegistry();
        reg.Register(new BlockDefinition("base:stone", true, new Color32(1, 2, 3)));
        Assert.Throws<InvalidOperationException>(() => TerrainOneBuilder.Build(
            reg, PlainsOnly(), WorldGenDefault(), Ores(), new List<string>()));
    }

    [Fact]
    public void OreWhoseBlockIsMissingIsSkippedWithWarning()
    {
        var reg = new BlockRegistry();
        foreach (var name in new[] { "base:stone", "base:dirt", "base:grass", "base:water", "base:sand", "base:copper_ore" })
            reg.Register(new BlockDefinition(name, true, new Color32(1, 2, 3)));
        var warnings = new List<string>();
        var settings = TerrainOneBuilder.Build(reg, PlainsOnly(), WorldGenDefault(),
            Ores("base:copper", "base:gold", "base:iron"), warnings);

        Assert.Single(settings.Ores);
        Assert.Equal(2, warnings.Count);
        Assert.True(warnings.Any(w => w.Contains("base:gold")) && warnings.Any(w => w.Contains("base:iron")));
    }
}
