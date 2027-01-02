using SandBox.Core;

namespace Core.Tests;

public class ShapeJsonTests : IDisposable
{
    private readonly string _tmp = Path.Combine(Path.GetTempPath(), "shapejson_" + Guid.NewGuid().ToString("N"));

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
        var items = new ItemRegistry();
        new ModLoader(blocks, items, report).LoadMods(_tmp);
        return (report, blocks);
    }

    private static string Block(string shape) =>
        "{\"id\":\"t:x\",\"opaque\":false,\"color\":[1,2,3],\"shape\":" + shape + "}";

    private const string FenceShape = @"{
    ""group"": ""fence"",
    ""center"": { ""min"": [0.375, 0, 0.375], ""max"": [0.625, 1, 0.625] },
    ""arms"": [
      { ""when"": { ""neighbor_group"": ""fence"", ""dir"": ""north"" }, ""min"": [0.4375, 0, 0], ""max"": [0.5625, 1, 0.375] },
      { ""when"": { ""neighbor_group"": ""fence"", ""dir"": ""south"" }, ""min"": [0.4375, 0, 0.625], ""max"": [0.5625, 1, 1] },
      { ""when"": { ""neighbor_group"": ""fence"", ""dir"": ""east"" },  ""min"": [0.625, 0, 0.4375], ""max"": [1, 1, 0.5625] },
      { ""when"": { ""neighbor_group"": ""fence"", ""dir"": ""west"" },  ""min"": [0, 0, 0.4375], ""max"": [0.375, 1, 0.5625] }
    ]
  }";

    [Fact]
    public void Fence_ParsesShape()
    {
        var (report, blocks) = LoadBlock(Block(FenceShape));
        Assert.Empty(report.Warnings);
        var shape = blocks.Get(blocks.IdOf("t:x")).Shape!;
        Assert.Equal("fence", shape.Group);
        Assert.False(shape.HasFacing);
        Assert.Equal(new Box(new Vec3(0.375f, 0, 0.375f), new Vec3(0.625f, 1, 0.625f)), shape.Center);
        Assert.Equal(4, shape.Arms.Count);
        Assert.Equal(new ArmCondition("fence", Direction.East, null), shape.Arms[2].When);
        Assert.Equal(new Box(new Vec3(0.625f, 0, 0.4375f), new Vec3(1, 1, 0.5625f)), shape.Arms[2].Part);
    }

    [Fact]
    public void Stairs_ParsesFacingAndAlwaysArm()
    {
        var (report, blocks) = LoadBlock(Block(@"{
  ""group"": ""stairs"", ""facing"": true,
  ""center"": { ""min"": [0, 0, 0], ""max"": [1, 0.5, 1] },
  ""arms"": [
    { ""min"": [0, 0.5, 0], ""max"": [1, 1, 0.5] },
    { ""when"": { ""neighbor_group"": ""stairs"", ""dir"": ""south"", ""facing"": ""east"" }, ""min"": [0, 0.5, 0.5], ""max"": [0.5, 1, 1] }
  ] }"));
        Assert.Empty(report.Warnings);
        var shape = blocks.Get(blocks.IdOf("t:x")).Shape!;
        Assert.True(shape.HasFacing);
        Assert.Null(shape.Arms[0].When);
        Assert.Equal(Facing.East, shape.Arms[1].When!.NeighborFacing);
    }

    [Fact]
    public void BlockWithoutShape_HasNullShape()
    {
        var dir = Path.Combine(_tmp, "t", "blocks");
        Directory.CreateDirectory(dir);
        File.WriteAllText(Path.Combine(dir, "a.json"), "{\"id\":\"t:x\",\"color\":[1,2,3]}");
        var blocks = new BlockRegistry();
        new ModLoader(blocks, new ItemRegistry(), new LoadReport()).LoadMods(_tmp);
        Assert.Null(blocks.Get(blocks.IdOf("t:x")).Shape);
    }

    [Theory]
    [InlineData(@"{""group"":""g"",""center"":{""min"":[0.6,0,0],""max"":[0.5,1,1]},""arms"":[]}")]
    [InlineData(@"{""group"":""g"",""center"":{""min"":[0.5,0,0],""max"":[0.5,1,1]},""arms"":[]}")]
    [InlineData(@"{""group"":""g"",""center"":{""min"":[0,0,0],""max"":[1,1.5,1]},""arms"":[]}")]
    [InlineData(@"{""group"":""g"",""center"":{""min"":[0,0,0],""max"":[1,1,1]},""arms"":[{""when"":{""neighbor_group"":""g"",""dir"":""northeast""},""min"":[0,0,0],""max"":[1,1,1]}]}")]
    [InlineData(@"{""group"":"""",""center"":{""min"":[0,0,0],""max"":[1,1,1]},""arms"":[]}")]
    [InlineData(@"{""group"":""g"",""center"":{""min"":[0,0,0],""max"":[1,1,1]},""arms"":[{""when"":{""neighbor_group"":"""",""dir"":""north""},""min"":[0,0,0],""max"":[1,1,1]}]}")]
    [InlineData(@"{""group"":""g"",""center"":{""min"":[0,0,0],""max"":[1,1,1]},""arms"":[{""when"":{""neighbor_group"":""g"",""dir"":""north"",""facing"":""up""},""min"":[0,0,0],""max"":[1,1,1]}]}")]
    [InlineData(@"{""group"":""g"",""center"":{""min"":[0,0,0],""max"":[1,1,1]},""arms"":[{""colour"":1,""min"":[0,0,0],""max"":[1,1,1]}]}")]
    [InlineData(@"{""grup"":""g"",""group"":""g"",""center"":{""min"":[0,0,0],""max"":[1,1,1]},""arms"":[]}")]
    public void InvalidShape_DropsDefinitionWithWarning(string shape)
    {
        var (report, blocks) = LoadBlock(Block(shape));
        Assert.False(blocks.TryIdOf("t:x", out _));
        Assert.Single(report.Warnings);
    }

    [Fact]
    public void UnknownNeighborGroup_DropsDefinitionWithWarning()
    {
        // 綴りの誤り（fense）。どのブロックも group "fense" を持たないので、読み込みで拒否する（Issue #72）。
        var (report, blocks) = LoadBlock(Block(@"{
  ""group"": ""fence"",
  ""center"": { ""min"": [0.375, 0, 0.375], ""max"": [0.625, 1, 0.625] },
  ""arms"": [
    { ""when"": { ""neighbor_group"": ""fense"", ""dir"": ""north"" }, ""min"": [0.4375, 0, 0], ""max"": [0.5625, 1, 0.375] }
  ] }"));
        Assert.False(blocks.TryIdOf("t:x", out _));
        Assert.Single(report.Warnings);
    }

    [Fact]
    public void NeighborGroupRegisteredByEarlierBlock_IsAccepted()
    {
        var dir = Path.Combine(_tmp, "t", "blocks");
        Directory.CreateDirectory(dir);
        File.WriteAllText(Path.Combine(dir, "a.json"),
            "{\"id\":\"t:pane\",\"color\":[1,2,3],\"shape\":{\"group\":\"pane\",\"center\":{\"min\":[0,0,0],\"max\":[1,1,1]}}}");
        File.WriteAllText(Path.Combine(dir, "b.json"), Block(@"{
  ""group"": ""fence"",
  ""center"": { ""min"": [0.375, 0, 0.375], ""max"": [0.625, 1, 0.625] },
  ""arms"": [
    { ""when"": { ""neighbor_group"": ""pane"", ""dir"": ""north"" }, ""min"": [0.4375, 0, 0], ""max"": [0.5625, 1, 0.375] }
  ] }").Replace("t:x", "t:y"));
        var report = new LoadReport();
        var blocks = new BlockRegistry();
        new ModLoader(blocks, new ItemRegistry(), report).LoadMods(_tmp);
        Assert.Empty(report.Warnings);
        Assert.True(blocks.TryIdOf("t:y", out _));
    }
}
