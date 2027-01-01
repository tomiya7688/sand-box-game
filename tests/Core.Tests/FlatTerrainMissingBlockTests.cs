using SandBox.Core;
using Xunit;

namespace Core.Tests;

/// <summary>
/// 本体 mod の必須ブロック（石・土・草）が 1 つ欠けても平らな地形は起動する。欠けたブロックは
/// 決まった代わりのブロックで置き換え、警告を残す。空気は地面に使わない（Issue #366）。
/// 代わりのブロック: 草→土、土→石、石→土。3 つとも欠けたときは起動できず false を返す。
/// </summary>
public class FlatTerrainMissingBlockTests
{
    private static readonly string[] Required = { "base:stone", "base:dirt", "base:grass" };

    private static BlockRegistry RegistryWithout(params string[] missing)
    {
        var reg = new BlockRegistry();
        foreach (var name in Required)
            if (Array.IndexOf(missing, name) < 0) reg.Register(new BlockDefinition(name, true, new Color32(1, 2, 3)));
        return reg;
    }

    /// <summary>mods/base/worldgen/default.json の flat_substitutes と同じ内容。</summary>
    private static IReadOnlyDictionary<string, IReadOnlyList<string>> Subs() => new Dictionary<string, IReadOnlyList<string>>
    {
        ["stone"] = new[] { "base:dirt", "base:grass" },
        ["dirt"] = new[] { "base:stone", "base:grass" },
        ["grass"] = new[] { "base:dirt", "base:stone" },
    };

    /// <summary>欠けたブロックに対する代わりのブロック（Issue #366 の決まり）。</summary>
    private static string Replacement(string missing) => missing switch
    {
        "base:grass" => "base:dirt",
        "base:dirt" => "base:stone",
        "base:stone" => "base:dirt",
        _ => throw new ArgumentOutOfRangeException(nameof(missing)),
    };

    [Theory]
    [InlineData("base:stone")]
    [InlineData("base:grass")]
    [InlineData("base:dirt")]
    public void TryCreate_OneRequiredBlockMissing_StillStarts_AndReportsWarning(string missing)
    {
        var reg = RegistryWithout(missing);
        var report = new LoadReport();

        var ok = FlatTerrainGenerator.TryCreate(reg, 10, FlatTestNames.Base, Subs(), report, out var gen);

        Assert.True(ok);
        Assert.NotNull(gen);
        var warning = Assert.Single(report.Warnings);
        Assert.Contains(missing, warning);
        Assert.Contains(Replacement(missing), warning);
    }

    [Theory]
    [InlineData("base:stone")]
    [InlineData("base:grass")]
    [InlineData("base:dirt")]
    public void MissingBlock_IsReplacedByDocumentedFallback_AndAirIsNeverGround(string missing)
    {
        var reg = RegistryWithout(missing);
        var fallback = Replacement(missing);
        // 代わりのブロックを使う層だけ置き換え、それ以外は元のブロックのまま
        ushort Expect(string name) => reg.IdOf(name == missing ? fallback : name);

        var chunk = new FlatTerrainGenerator(reg, 10, FlatTestNames.Base, Subs()).Generate(new ChunkPos(0, 0), 1);

        for (int z = 0; z < Chunk.SizeXZ; z++)
        for (int x = 0; x < Chunk.SizeXZ; x++)
        {
            Assert.Equal(Expect("base:grass"), chunk.Get(x, 10, z));
            Assert.Equal(Expect("base:dirt"), chunk.Get(x, 9, z));
            Assert.Equal(Expect("base:stone"), chunk.Get(x, 0, z));
            Assert.NotEqual(0, chunk.Get(x, 10, z));
        }
    }

    [Fact]
    public void TryCreate_AllBlocksPresent_ReturnsTrue_WithoutWarnings()
    {
        var reg = RegistryWithout();
        var report = new LoadReport();

        var ok = FlatTerrainGenerator.TryCreate(reg, 10, FlatTestNames.Base, Subs(), report, out var gen);

        Assert.True(ok);
        Assert.NotNull(gen);
        Assert.Empty(report.Warnings);
    }

    [Fact]
    public void TryCreate_AllRequiredBlocksMissing_ReturnsFalse_WithWarnings()
    {
        var reg = RegistryWithout(Required);
        var report = new LoadReport();

        var ok = FlatTerrainGenerator.TryCreate(reg, 10, FlatTestNames.Base, Subs(), report, out var gen);

        Assert.False(ok);
        Assert.Null(gen);
        Assert.Equal(Required.Length, report.Warnings.Count);
    }
}
