using SandBox.Core;

namespace Core.Tests;

// 条件 JSON の境界値（既存テストに無いもの）: signal_at_least 0、空の all、not の二重入れ子。
// chance の den 0 は ChanceConditionTests で既に拒否を確認しているので、ここでは重ねない。
public class ConditionParseEdgeTests : IDisposable
{
    private readonly string _tmp = Path.Combine(Path.GetTempPath(), "condedge_" + Guid.NewGuid().ToString("N"));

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
    public void SignalAtLeast_Zero_ParsesAsZeroLevel()
    {
        Assert.Equal(new SignalAtLeastCondition(0), LoadOk("""{"signal_at_least":0}"""));
    }

    [Fact]
    public void All_EmptyList_IsRejectedWithPath()
    {
        var (report, reg) = Load("""{"all":[]}""");
        var warning = Assert.Single(report.Warnings);
        Assert.Contains("when.all", warning);
        Assert.Contains("空でない配列", warning);
        Assert.Equal(0, reg.Count);
    }

    [Fact]
    public void Not_WrappingNot_ParsesAsNestedNot()
    {
        Assert.Equal(
            new NotCondition(new NotCondition(new SignalAtLeastCondition(1))),
            LoadOk("""{"not":{"not":{"signal_at_least":1}}}"""));
    }
}
