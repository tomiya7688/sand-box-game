using SandBox.Core;
using Xunit;

namespace Core.Tests;

/// <summary>
/// Issue #366 のレビュー指摘への対応。
/// (1) 報告を省いた直接構築でも、代わりを使えば警告を残す（黙って代わりを使わない）。
/// (2) 代わりのブロックは mod の worldgen JSON（flat_substitutes）から読む。JSON が無ければ C# は ID を推測せず、欠けた役割を報告して失敗する。
/// (3) 石・土・草の 3 つとも欠けたときは、空気で起動せず、明確な例外を投げる（TryCreate は false）。
/// </summary>
public class FlatTerrainSubstitutesTests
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
    private static IReadOnlyDictionary<string, IReadOnlyList<string>> BaseSubstitutes() => new Dictionary<string, IReadOnlyList<string>>
    {
        ["stone"] = new[] { "base:dirt", "base:grass" },
        ["dirt"] = new[] { "base:stone", "base:grass" },
        ["grass"] = new[] { "base:dirt", "base:stone" },
    };

    // 旧 C# 表（草→土）と違う代わり（草→石）を宣言する。JSON を読んでいれば草の層は石になる
    private const string JsonWithCustomSubstitute = """
        {
          "stone": "base:stone",
          "water": "base:water",
          "water_bed": "base:sand",
          "sea_level": 60,
          "noise_cell": 32,
          "flat_substitutes": { "stone": ["base:grass"], "dirt": ["base:grass"], "grass": ["base:stone"] }
        }
        """;

    // (1) 報告を省いた直接構築で、代わりを使った警告が残る
    [Fact]
    public void DirectConstruction_WithoutReport_RecordsSubstitutionWarning()
    {
        var reg = RegistryWithout("base:grass");

        var gen = new FlatTerrainGenerator(reg, 10, FlatTestNames.Base, BaseSubstitutes());

        var warning = Assert.Single(gen.Report.Warnings);
        Assert.Contains("base:grass", warning);
        Assert.Contains("base:dirt", warning);
    }

    [Fact]
    public void DirectConstruction_AllBlocksPresent_HasNoWarnings()
    {
        var gen = new FlatTerrainGenerator(RegistryWithout(), 10, FlatTestNames.Base, BaseSubstitutes());

        Assert.Empty(gen.Report.Warnings);
    }

    // (2) 代わりは JSON の宣言どおり（C# 表ではない）
    [Fact]
    public void MissingBlock_UsesJsonDeclaredSubstitute()
    {
        var wg = WorldGenJson.Parse(JsonWithCustomSubstitute, "base:default", out var error);
        Assert.True(wg is not null, error);
        var reg = RegistryWithout("base:grass");
        var stoneId = reg.IdOf("base:stone");

        var chunk = new FlatTerrainGenerator(reg, 10, FlatTestNames.Base, wg!.FlatSubstitutes).Generate(new ChunkPos(0, 0), 1);

        // 草の層（y=10）は JSON の代わり base:stone。C# 表なら base:dirt になる
        Assert.Equal(stoneId, chunk.Get(0, 10, 0));
    }

    // (2) JSON が無ければ C# は ID を推測せず、欠けた役割を報告して失敗する
    [Fact]
    public void MissingBlock_WithoutJsonSubstitutes_FailsAndNamesMissingRole()
    {
        var reg = RegistryWithout("base:grass");

        var ex = Assert.Throws<InvalidOperationException>(() => new FlatTerrainGenerator(reg, 10, FlatTestNames.Base, null));

        Assert.Contains("base:grass", ex.Message);
    }

    [Fact]
    public void MissingBlock_WithoutJsonSubstitutes_TryCreateReturnsFalse_WithWarning()
    {
        var reg = RegistryWithout("base:grass");
        var report = new LoadReport();

        Assert.False(FlatTerrainGenerator.TryCreate(reg, 10, FlatTestNames.Base, null, report, out var gen));
        Assert.Null(gen);
        var warning = Assert.Single(report.Warnings);
        Assert.Contains("base:grass", warning);
    }

    // (3) 3 つとも欠けると、空気で起動せず明確な例外
    [Fact]
    public void AllThreeRequiredMissing_Constructor_ThrowsClearError_NotStartedWithAir()
    {
        var reg = RegistryWithout(Required);

        var ex = Assert.Throws<InvalidOperationException>(() => new FlatTerrainGenerator(reg, 10, FlatTestNames.Base, BaseSubstitutes()));

        foreach (var name in Required) Assert.Contains(name, ex.Message);
    }

    [Fact]
    public void AllThreeRequiredMissing_TryCreate_ReturnsFalse_AndWarnsForEach()
    {
        var reg = RegistryWithout(Required);
        var report = new LoadReport();

        var ok = FlatTerrainGenerator.TryCreate(reg, 10, FlatTestNames.Base, BaseSubstitutes(), report, out var gen);

        Assert.False(ok);
        Assert.Null(gen);
        Assert.Equal(Required.Length, report.Warnings.Count);
    }
}
