using SandBox.Core;
using Xunit;

namespace Core.Tests;

// 生成定義の指紋（設計 §5.2・§6）。定義が変わったら違う値になり、保存済みの値とずれたら警告する。
public class GeneratorFingerprintTests
{
    private static BiomeDefinition Plains() =>
        new("base:plains", 0.0, 0.0, 64, 8, "base:grass", "base:dirt", 3, Array.Empty<string>());

    private static WorldGenDefinition WorldGen(int sea = 60) =>
        new("base:default", "base:stone", "base:water", "base:sand", sea, 32, 0);

    private static readonly OreDefinition[] Ores =
    {
        new("base:copper", "base:copper_ore", 20, 55, 10, 6),
        new("base:gold", "base:gold_ore", 5, 30, 2, 4),
        new("base:iron", "base:iron_ore", 5, 50, 8, 6),
    };

    [Fact]
    public void SameDefinitions_GiveSameFingerprint_AndItIs16HexDigits()
    {
        var a = GeneratorFingerprint.Compute(Plains(), WorldGen(), Ores);
        var b = GeneratorFingerprint.Compute(Plains(), WorldGen(), Ores);
        Assert.Equal(a, b);
        Assert.Matches("^[0-9a-f]{16}$", a);
    }

    [Fact]
    public void OreOrderInInput_DoesNotChangeFingerprint()
    {
        var reversed = Ores.Reverse().ToArray();
        Assert.Equal(GeneratorFingerprint.Compute(Plains(), WorldGen(), Ores),
                     GeneratorFingerprint.Compute(Plains(), WorldGen(), reversed));
    }

    [Fact]
    public void ChangedSeaLevel_ChangesFingerprint()
    {
        Assert.NotEqual(GeneratorFingerprint.Compute(Plains(), WorldGen(60), Ores),
                        GeneratorFingerprint.Compute(Plains(), WorldGen(61), Ores));
    }

    [Fact]
    public void ChangedOreAttempts_ChangesFingerprint()
    {
        var changed = Ores.Select(o => o.Id == "base:gold" ? o with { Attempts = 3 } : o).ToArray();
        Assert.NotEqual(GeneratorFingerprint.Compute(Plains(), WorldGen(), Ores),
                        GeneratorFingerprint.Compute(Plains(), WorldGen(), changed));
    }

    [Fact]
    public void NoStoredValue_IsNotAMismatch()
    {
        Assert.Null(GeneratorFingerprint.Mismatch(null, "0123456789abcdef"));
    }

    [Fact]
    public void SameStoredValue_IsNotAMismatch()
    {
        Assert.Null(GeneratorFingerprint.Mismatch("0123456789abcdef", "0123456789abcdef"));
    }

    [Fact]
    public void DifferentStoredValue_WarnsWithFingerprintWord()
    {
        var warning = GeneratorFingerprint.Mismatch("0123456789abcdef", "fedcba9876543210");
        Assert.NotNull(warning);
        Assert.Contains("指紋", warning);
    }
}
