using SandBox.Core;
using Xunit;

namespace Core.Tests;

// #69: 台本の setup.containers（初期の容器の中身）の読み込み。位置と個数の誤りは拒否する。
public class ScenarioContainersTests
{
    private const string Head = "{\"name\":\"c\",\"setup\":{\"blocks\":[{\"block\":\"base:chest\",\"pos\":[1,2,3]}],\"containers\":";
    private const string Tail = "},\"steps\":[{\"wait\":0.5},{\"snap\":\"a\",\"expect\":[{\"look_block\":null}]}]}";

    [Fact]
    public void Containers_ParsePositionAndItems()
    {
        var s = ScenarioJson.Parse(Head + "[{\"pos\":[1,2,3],\"items\":{\"base:stone_item\":3}}]" + Tail, out var error);

        Assert.NotNull(s);
        Assert.Equal("", error);
        var c = Assert.Single(s!.Setup.Containers!);
        Assert.Equal(new WorldPos(1, 2, 3), c.Pos);
        Assert.Equal(3, c.Items["base:stone_item"]);
    }

    [Theory]
    [InlineData("{\"items\":{}}")]
    [InlineData("{\"pos\":[1,2,3]}")]
    [InlineData("{\"pos\":[1,2,3],\"items\":{\"not an id\":1}}")]
    [InlineData("{\"pos\":[1,2,3],\"items\":{\"base:a\":0}}")]
    [InlineData("{\"pos\":[1,2,3],\"items\":{\"base:a\":10000}}")]
    [InlineData("{\"pos\":[1,2,3],\"items\":{},\"extra\":1}")]
    public void Containers_RejectBadEntries(string entry)
    {
        var s = ScenarioJson.Parse(Head + "[" + entry + "]" + Tail, out var error);

        Assert.Null(s);
        Assert.False(string.IsNullOrEmpty(error));
    }
}
