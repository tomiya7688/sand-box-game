using SandBox.Core;
using Xunit;

namespace Core.Tests;

// Issue #485: 鉱石のブロックが登録されていないとき、地形から外し、警告に鉱石の名前とブロック ID を出し、指紋にも入れない。
// 欠けているブロック ID は鉱石の定義（OreDefinition.Block）から読む。C# には書かない。
public class MissingOreBlockTests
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

    private static OreDefinition Missing() => new("base:iron", "base:iron_ore", 5, 50, 8, 6);

    [Fact]
    public void MissingOreBlock_WarningNamesOreAndBlockId()
    {
        var ore = Missing();
        var ores = new OreRegistry();
        ores.Register(new OreDefinition("base:copper", "base:copper_ore", 20, 55, 10, 6));
        ores.Register(ore);

        var warnings = new List<string>();
        TerrainOneStart.Create(Blocks("base:copper_ore"), Plains(), WorldGen(), ores, 1234, null, warnings);

        Assert.Contains(warnings, w => w.Contains(ore.Id) && w.Contains(ore.Block));
    }

    [Fact]
    public void MissingOreBlock_FingerprintEqualsWorldWithThatOreRemoved()
    {
        var ore = Missing();
        var withMissing = new OreRegistry();
        withMissing.Register(new OreDefinition("base:copper", "base:copper_ore", 20, 55, 10, 6));
        withMissing.Register(ore);

        var withoutOre = new OreRegistry();
        withoutOre.Register(new OreDefinition("base:copper", "base:copper_ore", 20, 55, 10, 6));

        var blocks = Blocks("base:copper_ore");
        var a = TerrainOneStart.Create(blocks, Plains(), WorldGen(), withMissing, 1234, null, new List<string>());
        var b = TerrainOneStart.Create(blocks, Plains(), WorldGen(), withoutOre, 1234, null, new List<string>());

        Assert.Equal(b.Fingerprint, a.Fingerprint);
    }
}
