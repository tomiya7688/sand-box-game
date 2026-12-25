using SandBox.Core;

namespace Core.Tests;

// 形状 JSON（ShapeJson.cs）が明示的に扱う入力の境界を確かめる。
// 挙動は実装が既に定めているものだけを書く。
public class ShapeJsonEdgeTests : IDisposable
{
    private readonly string _tmp = Path.Combine(Path.GetTempPath(), "shapejsonedge_" + Guid.NewGuid().ToString("N"));

    public void Dispose()
    {
        if (Directory.Exists(_tmp)) Directory.Delete(_tmp, true);
    }

    private (LoadReport report, BlockRegistry blocks) LoadBlock(string json)
    {
        var dir = Path.Combine(_tmp, "t", "blocks");
        Directory.CreateDirectory(dir);
        File.WriteAllText(Path.Combine(dir, "a.json"), json);
        var report = new LoadReport();
        var blocks = new BlockRegistry();
        new ModLoader(blocks, new ItemRegistry(), report).LoadMods(_tmp);
        return (report, blocks);
    }

    private static string Block(string shape) =>
        "{\"id\":\"t:x\",\"opaque\":false,\"color\":[1,2,3],\"shape\":" + shape + "}";

    private const string Center = @"""center"":{""min"":[0,0,0],""max"":[1,1,1]}";

    // 未知の facing 値（when.facing は north/east/south/west のみ）は定義ごと拒否して警告 1 件。
    [Theory]
    [InlineData("up")]
    [InlineData("northeast")]
    [InlineData("North")]
    [InlineData("")]
    public void UnknownWhenFacing_DropsDefinitionWithWarning(string facing)
    {
        var (report, blocks) = LoadBlock(Block(
            "{\"group\":\"g\"," + Center + ",\"arms\":[{\"when\":{\"neighbor_group\":\"g\",\"dir\":\"north\",\"facing\":\"" + facing + "\"},\"min\":[0,0,0],\"max\":[1,1,1]}]}"));
        Assert.False(blocks.TryIdOf("t:x", out _));
        Assert.Single(report.Warnings);
    }

    // shape.facing は真偽値のみ。文字列の方角名は拒否して警告 1 件。
    [Fact]
    public void NonBooleanShapeFacing_DropsDefinitionWithWarning()
    {
        var (report, blocks) = LoadBlock(Block("{\"group\":\"g\",\"facing\":\"east\"," + Center + ",\"arms\":[]}"));
        Assert.False(blocks.TryIdOf("t:x", out _));
        Assert.Single(report.Warnings);
    }

    // group が無い（キーごと欠けている）場合は拒否して警告 1 件。
    [Fact]
    public void MissingGroup_DropsDefinitionWithWarning()
    {
        var (report, blocks) = LoadBlock(Block("{" + Center + ",\"arms\":[]}"));
        Assert.False(blocks.TryIdOf("t:x", out _));
        Assert.Single(report.Warnings);
    }

    // arms が空配列のときは拒否せず、腕 0 本の形として読む。警告も出ない。
    [Fact]
    public void EmptyArms_IsAcceptedWithNoArms()
    {
        var (report, blocks) = LoadBlock(Block("{\"group\":\"g\"," + Center + ",\"arms\":[]}"));
        Assert.Empty(report.Warnings);
        var shape = blocks.Get(blocks.IdOf("t:x")).Shape!;
        Assert.Equal("g", shape.Group);
        Assert.Empty(shape.Arms);
    }

    // center の成分が 0 未満、または 1 より大きい場合は拒否して警告 1 件。
    [Theory]
    [InlineData("{\"min\":[-0.1,0,0],\"max\":[1,1,1]}")]
    [InlineData("{\"min\":[0,0,0],\"max\":[1.0001,1,1]}")]
    [InlineData("{\"min\":[0,0,0],\"max\":[1,1,2]}")]
    public void CenterComponentOutsideUnitRange_DropsDefinitionWithWarning(string centerBox)
    {
        var (report, blocks) = LoadBlock(Block("{\"group\":\"g\",\"center\":" + centerBox + ",\"arms\":[]}"));
        Assert.False(blocks.TryIdOf("t:x", out _));
        Assert.Single(report.Warnings);
    }

    // 0 と 1 ちょうどは範囲内として受け入れる（境界の両端）。
    [Fact]
    public void CenterAtUnitRangeBounds_IsAccepted()
    {
        var (report, blocks) = LoadBlock(Block("{\"group\":\"g\",\"center\":{\"min\":[0,0,0],\"max\":[1,1,1]},\"arms\":[]}"));
        Assert.Empty(report.Warnings);
        Assert.True(blocks.TryIdOf("t:x", out _));
    }
}
