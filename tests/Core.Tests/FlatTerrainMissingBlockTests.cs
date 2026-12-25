using SandBox.Core;
using Xunit;

namespace Core.Tests;

/// <summary>本体 mod の必須ブロックが欠けたとき、起動時に例外で落とさず警告として報告する（Issue #366）。</summary>
public class FlatTerrainMissingBlockTests
{
    private static BlockRegistry RegistryWithout(string missing)
    {
        var reg = new BlockRegistry();
        foreach (var name in new[] { "base:stone", "base:dirt", "base:grass" })
            if (name != missing) reg.Register(new BlockDefinition(name, true, new Color32(1, 2, 3)));
        return reg;
    }

    [Theory]
    [InlineData("base:stone")]
    [InlineData("base:grass")]
    [InlineData("base:dirt")]
    public void TryCreate_MissingRequiredBlock_ReturnsFalse_AndReportsWarning(string missing)
    {
        var reg = RegistryWithout(missing);
        var report = new LoadReport();

        var ok = FlatTerrainGenerator.TryCreate(reg, 10, report, out var gen);

        Assert.False(ok);
        Assert.Null(gen);
        var warning = Assert.Single(report.Warnings);
        Assert.Contains(missing, warning);
    }

    [Fact]
    public void TryCreate_AllBlocksPresent_ReturnsTrue_WithoutWarnings()
    {
        var reg = new BlockRegistry();
        foreach (var name in new[] { "base:stone", "base:dirt", "base:grass" })
            reg.Register(new BlockDefinition(name, true, new Color32(1, 2, 3)));
        var report = new LoadReport();

        var ok = FlatTerrainGenerator.TryCreate(reg, 10, report, out var gen);

        Assert.True(ok);
        Assert.NotNull(gen);
        Assert.Empty(report.Warnings);
    }
}
