using SandBox.Core;
using Xunit;

namespace Core.Tests;

// 洞窟の名前（掘ってよいブロック）の境界を固定する。並び順は序数順に直すので、順番が違っても指紋は同じ。
// カンマと null は区切り文字・値の欠けになるので、例外にする。
public class GeneratorFingerprintCaveNamesTests
{
    private static BiomeDefinition Plains() =>
        new("base:plains", 0.0, 0.0, 64, 8, "base:grass", "base:dirt", 3, Array.Empty<string>());

    private static WorldGenDefinition WorldGen() =>
        new("base:default", "base:stone", "base:water", "base:sand", 60, 32, 0);

    private static readonly OreDefinition[] Ores =
    {
        new("base:copper", "base:copper_ore", 20, 55, 10, 6),
    };

    [Fact]
    public void SameNamesInDifferentOrder_GiveSameFingerprint_BecauseCodeSortsOrdinal()
    {
        // 現在の実装は序数順に並べ直すので、渡す順が違っても同じ指紋になる。
        var a = GeneratorFingerprint.Compute(Plains(), WorldGen(), Ores,
            caveCarveNames: new[] { "base:stone", "base:dirt", "base:grass" });
        var b = GeneratorFingerprint.Compute(Plains(), WorldGen(), Ores,
            caveCarveNames: new[] { "base:grass", "base:stone", "base:dirt" });
        Assert.Equal(a, b);
    }

    [Fact]
    public void NameContainingComma_Throws()
    {
        Assert.Throws<ArgumentException>(() =>
            GeneratorFingerprint.Compute(Plains(), WorldGen(), Ores,
                caveCarveNames: new[] { "base:stone", "base:a,b" }));
    }

    [Fact]
    public void NullEntry_Throws()
    {
        Assert.Throws<ArgumentException>(() =>
            GeneratorFingerprint.Compute(Plains(), WorldGen(), Ores,
                caveCarveNames: new string?[] { "base:stone", null }!));
    }
}
