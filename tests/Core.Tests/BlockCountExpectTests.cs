using SandBox.Core;

namespace Core.Tests;

/// <summary>
/// 箱の中のブロックの数を確かめる検査（block_count）の試験（#390: 構造物の配置の数）。
/// 読み込み（台本の書式）と、照合（数が合うか）を確かめる。
/// </summary>
public class BlockCountExpectTests
{
    private static string SnapWith(string expectJson) =>
        "{\"name\":\"n\",\"setup\":{},\"steps\":[{\"snap\":\"a\",\"expect\":[" + expectJson + "]}]}";

    [Fact]
    public void ParsesBoxBlockAndCount()
    {
        var s = ScenarioJson.Parse(SnapWith("{\"block_count\":{\"from\":[8,9,9],\"to\":[11,11,12],\"block\":\"base:stone\",\"count\":6}}"), out var error);

        Assert.True(string.IsNullOrEmpty(error), error);
        var snap = Assert.IsType<SnapStep>(s!.Steps[0]);
        Assert.Equal(new BlockCountExpect(new WorldPos(8, 9, 9), new WorldPos(11, 11, 12), "base:stone", 6), snap.Expect[0]);
    }

    [Fact]
    public void ReversedBoxIsRejectedAtParse()
    {
        var s = ScenarioJson.Parse(SnapWith("{\"block_count\":{\"from\":[11,9,9],\"to\":[8,11,12],\"block\":\"base:stone\",\"count\":6}}"), out var error);

        Assert.Null(s);
        Assert.Contains("block_count", error);
        Assert.Contains("from は to 以下", error);
    }

    [Fact]
    public void NegativeCountIsRejectedAtParse()
    {
        var s = ScenarioJson.Parse(SnapWith("{\"block_count\":{\"from\":[0,0,0],\"to\":[1,1,1],\"block\":\"base:stone\",\"count\":-1}}"), out var error);

        Assert.Null(s);
        Assert.Contains("count", error);
    }

    [Fact]
    public void OversizedBoxIsRejectedAtParse()
    {
        var s = ScenarioJson.Parse(SnapWith("{\"block_count\":{\"from\":[0,0,0],\"to\":[1000,1000,1000],\"block\":\"base:stone\",\"count\":0}}"), out var error);

        Assert.Null(s);
        Assert.Contains("大きすぎ", error);
    }

    [Fact]
    public void CountMatchesOnlyWhenTheNumberOfBlocksInTheBoxIsEqual()
    {
        var world = new Dictionary<WorldPos, string>
        {
            [new WorldPos(8, 9, 9)] = "base:stone",
            [new WorldPos(9, 9, 9)] = "base:stone",
            [new WorldPos(10, 9, 9)] = "base:glass_pane", // 箱の中だが、別のブロック
            [new WorldPos(20, 9, 9)] = "base:stone",     // 箱の外
        };
        var probe = new MapProbe(world);
        var from = new WorldPos(8, 9, 9);
        var to = new WorldPos(11, 9, 9);

        var ok = ExpectationEvaluator.Evaluate(probe, new BlockCountExpect(from, to, "base:stone", 2));
        var bad = ExpectationEvaluator.Evaluate(probe, new BlockCountExpect(from, to, "base:stone", 3));

        Assert.True(ok.Passed);
        Assert.Equal("block_count", ok.Kind);
        Assert.False(bad.Passed);
        Assert.Equal("2", bad.Actual);
    }

    private sealed class MapProbe : IGameProbe
    {
        private readonly Dictionary<WorldPos, string> _world;
        public MapProbe(Dictionary<WorldPos, string> world) => _world = world;

        public string SelectedBlock() => throw new NotSupportedException();
        public string? LookBlock() => throw new NotSupportedException();
        public string? StateAt(WorldPos pos) => throw new NotSupportedException();
        public string? BlockAt(WorldPos pos) => _world.TryGetValue(pos, out var b) ? b : "base:air";
    }
}
