using SandBox.Core;
using Xunit;

namespace Core.Tests;

// 洞窟の設定を生成定義の指紋に含める（洞窟が有効なときだけ）。洞窟を無効にした指紋の値は変えない。
public class GeneratorFingerprintCaveTests
{
    private static BiomeDefinition Plains() =>
        new("base:plains", 0.0, 0.0, 64, 8, "base:grass", "base:dirt", 3, Array.Empty<string>());

    private static WorldGenDefinition WorldGen() =>
        new("base:default", "base:stone", "base:water", "base:sand", 60, 32, 0);

    private static readonly OreDefinition[] Ores =
    {
        new("base:copper", "base:copper_ore", 20, 55, 10, 6),
        new("base:gold", "base:gold_ore", 5, 30, 2, 4),
        new("base:iron", "base:iron_ore", 5, 50, 8, 6),
    };

    [Fact]
    public void WithCaves_DiffersFromWithoutCaves()
    {
        var without = GeneratorFingerprint.Compute(Plains(), WorldGen(), Ores);
        var with = GeneratorFingerprint.Compute(Plains(), WorldGen(), Ores,
            caveCarveNames: new[] { "base:stone", "base:dirt", "base:grass" });
        Assert.NotEqual(without, with);
    }

    [Fact]
    public void WithoutCaves_ValueIsUnchanged()
    {
        // 洞窟を入れる前の値（既存の保存済み世界と一致させるため、変えてはいけない）
        Assert.Equal("75dabf1fd5ca4495", GeneratorFingerprint.Compute(Plains(), WorldGen(), Ores));
    }
}
