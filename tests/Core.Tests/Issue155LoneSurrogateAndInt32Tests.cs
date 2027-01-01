using SandBox.Core;
using Xunit;

namespace Core.Tests;

// Issue #155: 構造物 JSON の単独サロゲートは場所つきで報告し、32 bit を超える整数は範囲の文言で報告する。
public class Issue155LoneSurrogateAndInt32Tests
{
    private static BlockRegistry Blocks() => StructureTestKit.LoadRealMods().Blocks;

    [Fact]
    public void LoneSurrogateInName_IsReportedWithItsPath()
    {
        var json = "{\"format\":1,\"name\":\"\\uD800\",\"size\":[1,1,1],\"palette\":[\"base:stone\"],\"cells\":[{\"p\":[0,0,0],\"b\":0}]}";

        var r = StructureTemplateJson.Parse(json, Blocks());

        Assert.Equal(StructureParseKind.Corrupt, r.Kind);
        Assert.Contains("name", r.Error);
        Assert.Contains("サロゲート", r.Error);
    }

    [Fact]
    public void LoneSurrogateInPalette_IsReportedWithItsIndexedPath()
    {
        var json = "{\"format\":1,\"size\":[1,1,1],\"palette\":[\"\\uD800\"],\"cells\":[{\"p\":[0,0,0],\"b\":0}]}";

        var r = StructureTemplateJson.Parse(json, Blocks());

        Assert.Equal(StructureParseKind.Corrupt, r.Kind);
        Assert.Contains("palette[0]", r.Error);
        Assert.Contains("サロゲート", r.Error);
    }

    [Fact]
    public void Int32OverflowInCellIndex_SaysOutOfRange_NotNotAnInteger()
    {
        var json = "{\"format\":1,\"size\":[1,1,1],\"palette\":[\"base:stone\"],\"cells\":[{\"p\":[0,0,0],\"b\":3000000000}]}";

        var r = StructureTemplateJson.Parse(json, Blocks());

        Assert.Equal(StructureParseKind.Corrupt, r.Kind);
        Assert.Contains("b", r.Error);
        Assert.Contains("32 bit", r.Error);
        Assert.DoesNotContain("整数である必要があります", r.Error);
    }

    [Fact]
    public void Int32OverflowInSize_SaysOutOfRange()
    {
        var json = "{\"format\":1,\"size\":[3000000000,1,1],\"palette\":[\"base:stone\"],\"cells\":[{\"p\":[0,0,0],\"b\":0}]}";

        var r = StructureTemplateJson.Parse(json, Blocks());

        Assert.Equal(StructureParseKind.Corrupt, r.Kind);
        Assert.Contains("size[0]", r.Error);
        Assert.Contains("32 bit", r.Error);
    }

    [Fact]
    public void NonInteger_StillSaysMustBeInteger()
    {
        var json = "{\"format\":1,\"size\":[1,1,1],\"palette\":[\"base:stone\"],\"cells\":[{\"p\":[0,0,0],\"b\":1.5}]}";

        var r = StructureTemplateJson.Parse(json, Blocks());

        Assert.Equal(StructureParseKind.Corrupt, r.Kind);
        Assert.Contains("整数である必要があります", r.Error);
    }
}
