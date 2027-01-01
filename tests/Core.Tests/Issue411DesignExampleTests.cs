using SandBox.Core;
using Xunit;

namespace Core.Tests;

// Issue #411: 設計書 docs/superpowers/specs/2026-12-26-world-generation-design.md §4 の例は、実装で読めること。
// 例の鉱石は replace を書かず（石だけを置き換える）、worldgen は noise_cell を書く。
public class Issue411DesignExampleTests
{
    [Fact]
    public void DesignOreExample_ParsesWithoutReplace()
    {
        var json = """{ "block": "base:iron_ore", "min_y": 5, "max_y": 50, "attempts": 8, "size": 6 }""";
        var ore = OreJson.Parse(json, "base:iron", out var error);
        Assert.True(ore is not null, error);
    }

    [Fact]
    public void DesignOreExample_WithReplace_IsRejectedAsUnknownKey()
    {
        // 旧の例（replace 付き）は未知のキーとして読み飛ばされる。設計書から外したことの根拠
        var json = """{ "block": "base:iron_ore", "replace": "base:stone", "min_y": 5, "max_y": 50, "attempts": 8, "size": 6 }""";
        var ore = OreJson.Parse(json, "base:iron", out var error);
        Assert.Null(ore);
        Assert.Contains("replace", error);
    }

    [Fact]
    public void DesignWorldGenExample_ParsesWithNoiseCell()
    {
        var json = """{ "stone": "base:stone", "water": "base:water", "water_bed": "base:sand", "sea_level": 60, "noise_cell": 32 }""";
        var wg = WorldGenJson.Parse(json, "base:default", out var error);
        Assert.True(wg is not null, error);
    }

    [Fact]
    public void DesignWorldGenExample_WithoutNoiseCell_IsRejected()
    {
        var json = """{ "stone": "base:stone", "water": "base:water", "water_bed": "base:sand", "sea_level": 60 }""";
        var wg = WorldGenJson.Parse(json, "base:default", out var error);
        Assert.Null(wg);
        Assert.Contains("noise_cell", error);
    }
}
