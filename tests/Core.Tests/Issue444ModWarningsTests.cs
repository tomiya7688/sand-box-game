using SandBox.Core;
using SandBox.Core.Art;
using Xunit;

namespace Core.Tests;

public class Issue444ModWarningsTests : ModWorkerTempMod
{
    // ---- #444 項目 1: バイオームの amplitude・filler_depth の範囲（黙って丸めない）
    [Theory]
    [InlineData("\"amplitude\": -8")]
    [InlineData("\"amplitude\": 100000")]
    [InlineData("\"filler_depth\": 100000")]
    public void Issue444_BiomeOutOfRangeAmplitudeOrFillerDepth_IsRejectedWithWarning(string field)
    {
        Write("biomes", "r.json", "{\"temperature\":0,\"humidity\":0,\"base_height\":64,\"top\":\"m:t\",\"filler\":\"m:f\"," + field + "}");
        var (loader, report, _, _, _) = Load();
        Assert.False(loader.Biomes.TryGet("m:r", out _));
        Assert.Contains(report.Warnings, w => w.Contains("r.json"));
    }

    [Fact]
    public void Issue444_BiomeInRangeAmplitudeAndFillerDepth_Loads()
    {
        Write("biomes", "ok.json", "{\"temperature\":0,\"humidity\":0,\"base_height\":64,\"amplitude\":254,\"top\":\"m:t\",\"filler\":\"m:f\",\"filler_depth\":254}");
        var (loader, _, _, _, _) = Load();
        Assert.True(loader.Biomes.TryGet("m:ok", out _));
    }

    // ---- #444 項目 4: バイオームの plants に存在しないブロックを書くと警告する
    [Fact]
    public void Issue444_BiomePlantsUnknownBlock_WarnsWithFile()
    {
        Write("biomes", "p.json", "{\"temperature\":0,\"humidity\":0,\"base_height\":64,\"top\":\"m:t\",\"filler\":\"m:f\",\"plants\":[\"m:nope\"]}");
        var (_, report, _, _, _) = Load();
        Assert.Contains(report.Warnings, w => w.Contains("p.json") && w.Contains("m:nope"));
    }

    // ---- #444 項目 2: エンティティの behavior が存在しなければ警告する
    [Fact]
    public void Issue444_EntityUnknownBehavior_WarnsWithFile()
    {
        Write("entities", "e.json", "{\"id\":\"m:e\",\"health\":5,\"speed\":1,\"behavior\":\"m:nope\"}");
        var (_, report, _, _, _) = Load();
        Assert.Contains(report.Warnings, w => w.Contains("e.json") && w.Contains("m:nope"));
    }

    // ---- #444 項目 3: any の枝に存在しないアイテムがあっても、有効な枝は生きる（警告は枝のこと）
    [Fact]
    public void Issue444_AnyBranchWithUnknownItem_WarnsOnlyThatBranch()
    {
        Write("behaviors", "any.json", "{\"id\":\"m:x\",\"initial\":\"s\",\"states\":{\"s\":{\"transitions\":[{\"to\":\"s\",\"when\":{\"any\":[{\"has\":{\"item\":\"m:nope\",\"count\":1}},{\"has\":{\"item\":\"base:stick\",\"count\":1}}]}}]}}}");
        var (_, report, _, _, _) = Load();
        Assert.Contains(report.Warnings, w => w.Contains("any.json") && w.Contains("枝だけ起きません"));
    }

    // ---- #444 項目 5: 構造物の name が空文字なら、表示名はファイル名（stem）になる
    [Fact]
    public void Issue444_StructureEmptyName_DisplaysFileStem()
    {
        Write("blocks", "s.json", "{ \"id\": \"m:s\", \"color\": [1,2,3] }");
        Write("structures", "blank.json", "{\"format\":1,\"name\":\"\",\"size\":[1,1,1],\"palette\":[\"m:s\"],\"cells\":[{\"p\":[0,0,0],\"b\":0}]}");
        var (loader, _, _, _, _) = Load();
        var entry = Assert.Single(loader.Structures.Entries, e => e.Id == "m:blank");
        Assert.Equal("blank", entry.DisplayName);
    }
}
