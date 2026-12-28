using SandBox.Core;

namespace Core.Tests;

public class ConditionJsonTests : IDisposable
{
    private readonly string _tmp = Path.Combine(Path.GetTempPath(), "condjson_" + Guid.NewGuid().ToString("N"));

    public void Dispose()
    {
        if (Directory.Exists(_tmp)) Directory.Delete(_tmp, true);
    }

    private (LoadReport Report, BehaviorRegistry Registry) Load(string when)
    {
        var dir = Path.Combine(_tmp, "t", "behaviors");
        Directory.CreateDirectory(dir);
        File.WriteAllText(Path.Combine(dir, "x.json"),
            "{\"id\":\"t:x\",\"initial\":\"a\",\"states\":{\"a\":{\"transitions\":[{\"to\":\"a\",\"when\":" + when + "}]}}}");
        // neighbor.block の参照先を解決できるよう、ブロックを 1 つ定義しておく
        var blocks = Path.Combine(_tmp, "base", "blocks");
        Directory.CreateDirectory(blocks);
        File.WriteAllText(Path.Combine(blocks, "door.json"), "{\"id\":\"base:door\",\"color\":[1,2,3]}");
        var report = new LoadReport();
        var reg = new BehaviorRegistry();
        new ModLoader(new BlockRegistry(), new ItemRegistry(), report, reg).LoadMods(_tmp);
        return (report, reg);
    }

    private Condition LoadOk(string when)
    {
        var (report, reg) = Load(when);
        Assert.Empty(report.Warnings);
        return reg.Get("t:x").States["a"].Transitions[0].When;
    }

    [Fact]
    public void Not_ParsesInnerCondition()
    {
        Assert.Equal(new NotCondition(new SignalAtLeastCondition(1)), LoadOk("""{"not":{"signal_at_least":1}}"""));
    }

    [Fact]
    public void Neighbor_ParsesAllFields()
    {
        Assert.Equal(new NeighborCondition(NeighborDir.Front, "base:door", "open"),
            LoadOk("""{"neighbor":{"dir":"front","block":"base:door","state":"open"}}"""));
        Assert.Equal(new NeighborCondition(NeighborDir.Front, "base:door", null),
            LoadOk("""{"neighbor":{"dir":"front","block":"base:door"}}"""));
        Assert.Equal(new NeighborCondition(NeighborDir.Front, null, "open"),
            LoadOk("""{"neighbor":{"dir":"front","state":"open"}}"""));
    }

    [Fact]
    public void NotInsideAll_Parses()
    {
        var c = Assert.IsType<AllCondition>(LoadOk("""{"all":[{"not":{"timer":3}},{"neighbor":{"dir":"up","state":"x"}}]}"""));
        Assert.Equal(2, c.Items.Count);
        Assert.IsType<NotCondition>(c.Items[0]);
        Assert.IsType<NeighborCondition>(c.Items[1]);
    }

    [Theory]
    [InlineData("""{"not":[{"timer":1}]}""", "when.not")]
    [InlineData("""{"not":{"timer":0}}""", "when.not.timer")]
    [InlineData("""{"neighbor":{"dir":"northeast","block":"base:door"}}""", "when.neighbor.dir")]
    [InlineData("""{"neighbor":{"dir":"front"}}""", "when.neighbor")]
    [InlineData("""{"neighbor":{"block":"base:door"}}""", "when.neighbor.dir")]
    [InlineData("""{"neighbor":{"dir":"front","block":"Bad Id"}}""", "when.neighbor.block")]
    [InlineData("""{"neighbor":{"dir":"front","state":""}}""", "when.neighbor.state")]
    [InlineData("""{"neighbor":{"dir":"front","state":"a","colour":1}}""", "when.neighbor: 未知のキーです: colour")]
    [InlineData("""{"not":{"timer":1},"timer":2}""", "条件のキーが複数あります")]
    [InlineData("""{"timer":-1}""", "when.timer: timer は 1 以上")]
    [InlineData("""{}""", "transitions[0].when: 条件のキーがありません")]
    public void InvalidConditions_DropDefinitionWithPath(string when, string expected)
    {
        var (report, reg) = Load(when);
        var warning = Assert.Single(report.Warnings);
        Assert.Contains(expected, warning);
        Assert.Equal(0, reg.Count);
    }
}
