using SandBox.Core;
using Xunit;

namespace Core.Tests;

// Issue #485: ブロックが無くて地形から外した鉱石は、指紋にも入れない。外した鉱石は警告に名前を出す。
public class Issue485OreFingerprintTests
{
    private static readonly string[] BaseBlocks = { "base:stone", "base:dirt", "base:grass", "base:water", "base:sand" };

    private static BlockRegistry Blocks(params string[] extra)
    {
        var reg = new BlockRegistry();
        foreach (var name in BaseBlocks.Concat(extra))
            reg.Register(new BlockDefinition(name, true, new Color32(1, 2, 3)));
        return reg;
    }

    private static BiomeRegistry Plains()
    {
        var biomes = new BiomeRegistry();
        biomes.Register(new BiomeDefinition("base:plains", 0.0, 0.0, 64, 8, "base:grass", "base:dirt", 3, Array.Empty<string>()));
        return biomes;
    }

    private static WorldGenRegistry WorldGen()
    {
        var wg = new WorldGenRegistry();
        wg.Register(new WorldGenDefinition("base:default", "base:stone", "base:water", "base:sand", 60, 32, 0));
        return wg;
    }

    private static OreRegistry Ores()
    {
        var reg = new OreRegistry();
        reg.Register(new OreDefinition("base:copper", "base:copper_ore", 20, 55, 10, 6));
        reg.Register(new OreDefinition("base:gold", "base:gold_ore", 5, 30, 2, 4));
        reg.Register(new OreDefinition("base:iron", "base:iron_ore", 5, 50, 8, 6));
        return reg;
    }

    [Fact]
    public void OreWithMissingBlock_FingerprintEqualsWorldgenWithoutThatOre()
    {
        // 鉄のブロック（base:iron_ore）が無い。鉄の定義はあるが置けない。
        var withMissing = TerrainOneStart.Create(
            Blocks("base:copper_ore", "base:gold_ore"), Plains(), WorldGen(), Ores(),
            1234, null, new List<string>());

        // 同じ worldgen で、鉄の定義を持たない（鉄を除いた）もの。
        var noIron = new OreRegistry();
        noIron.Register(new OreDefinition("base:copper", "base:copper_ore", 20, 55, 10, 6));
        noIron.Register(new OreDefinition("base:gold", "base:gold_ore", 5, 30, 2, 4));
        var reference = TerrainOneStart.Create(
            Blocks("base:copper_ore", "base:gold_ore"), Plains(), WorldGen(), noIron,
            1234, null, new List<string>());

        Assert.Equal(reference.Fingerprint, withMissing.Fingerprint);
    }

    [Fact]
    public void OreWithMissingBlock_DropIsReportedWithWarningNamingOre()
    {
        var warnings = new List<string>();
        TerrainOneStart.Create(
            Blocks("base:copper_ore", "base:gold_ore"), Plains(), WorldGen(), Ores(),
            1234, null, warnings);

        Assert.Contains(warnings, w => w.Contains("base:iron") && w.Contains("base:iron_ore"));
    }
}
