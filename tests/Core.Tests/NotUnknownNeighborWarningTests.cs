using SandBox.Core;
using Xunit;

namespace Core.Tests;

// #37: not の中の未知の neighbor.block は、NeverCondition に置き換えると not で反転して常に真になる。
// その事実を警告文に明記することを確かめる。
public class NotUnknownNeighborWarningTests : IDisposable
{
    private readonly string _tmp = Path.Combine(Path.GetTempPath(), "notunknown_" + Guid.NewGuid().ToString("N"));

    public void Dispose()
    {
        if (Directory.Exists(_tmp)) Directory.Delete(_tmp, true);
    }

    private LoadReport Load(string when)
    {
        var dir = Path.Combine(_tmp, "m", "behaviors");
        Directory.CreateDirectory(dir);
        File.WriteAllText(Path.Combine(dir, "x.json"),
            "{\"id\":\"t:x\",\"initial\":\"a\",\"states\":{\"a\":{\"transitions\":[{\"to\":\"a\",\"when\":" + when + "}]}}}");
        var report = new LoadReport();
        var reg = new BehaviorRegistry();
        new ModLoader(new BlockRegistry(), new ItemRegistry(), report, reg).LoadMods(_tmp);
        return report;
    }

    [Fact]
    public void UnknownNeighborInsideNot_WarningSaysConditionAlwaysTrue()
    {
        var report = Load("""{"not":{"neighbor":{"dir":"front","block":"t:nope"}}}""");
        var w = Assert.Single(report.Warnings);
        Assert.Contains("t:nope", w);
        Assert.Contains("常に真", w);
    }

    [Fact]
    public void UnknownNeighborOutsideNot_WarningDoesNotSayAlwaysTrue()
    {
        var report = Load("""{"neighbor":{"dir":"front","block":"t:nope"}}""");
        var w = Assert.Single(report.Warnings);
        Assert.Contains("t:nope", w);
        Assert.DoesNotContain("常に真", w);
    }

    [Fact]
    public void UnknownNeighborInsideDoubleNot_WarningDoesNotSayAlwaysTrue()
    {
        var report = Load("""{"not":{"not":{"neighbor":{"dir":"front","block":"t:nope"}}}}""");
        var w = Assert.Single(report.Warnings);
        Assert.Contains("t:nope", w);
        Assert.DoesNotContain("常に真", w);
    }
}
