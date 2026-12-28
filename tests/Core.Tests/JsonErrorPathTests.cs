using SandBox.Core;

namespace Core.Tests;

public class JsonErrorPathTests : IDisposable
{
    private readonly string _tmp = Path.Combine(Path.GetTempPath(), "jsonpath_" + Guid.NewGuid().ToString("N"));

    public void Dispose()
    {
        if (Directory.Exists(_tmp)) Directory.Delete(_tmp, true);
    }

    private void Write(string kind, string file, string json)
    {
        var dir = Path.Combine(_tmp, "m", kind);
        Directory.CreateDirectory(dir);
        File.WriteAllText(Path.Combine(dir, file), json);
    }

    private LoadReport LoadBehavior(string stateBody)
    {
        Write("behaviors", "x.json", "{\"id\":\"t:x\",\"initial\":\"a\",\"states\":{\"a\":" + stateBody + "}}");
        var report = new LoadReport();
        new ModLoader(new BlockRegistry(), new ItemRegistry(), report, new BehaviorRegistry()).LoadMods(_tmp);
        return report;
    }

    private LoadReport LoadAnimation(string keyframes)
    {
        Write("animations", "x.json", "{\"id\":\"t:x\",\"duration\":1.0,\"keyframes\":" + keyframes + "}");
        var report = new LoadReport();
        new ModLoader(new BlockRegistry(), new ItemRegistry(), report, new BehaviorRegistry(), new AnimationRegistry()).LoadMods(_tmp);
        return report;
    }

    [Fact]
    public void BehaviorError_HasExactPathFormat()
    {
        var report = LoadBehavior("""{"signal": 16, "transitions": []}""");
        var warning = Assert.Single(report.Warnings);
        Assert.EndsWith("states.a.signal: 0〜15 の整数である必要があります", warning);
    }

    [Theory]
    [InlineData("""{"signal":16}""", "states.a.signal")]
    [InlineData("""{"transitions":[{"to":"a","when":{"timer":1}},{"to":"a","when":{"timer":0}}]}""", "states.a.transitions[1].when.timer")]
    [InlineData("""{"transitions":[{"to":"a","when":{"all":[{"timer":1},{"signal_at_least":99}]}}]}""", "states.a.transitions[0].when.all[1].signal_at_least")]
    [InlineData("""{"colour":1}""", "states.a: 未知のキーです: colour")]
    [InlineData("""{"transitions":[{"when":{"timer":1}}]}""", "states.a.transitions[0].to")]
    public void BehaviorErrors_CarryJsonPath(string stateBody, string expected)
    {
        var report = LoadBehavior(stateBody);
        var warning = Assert.Single(report.Warnings);
        Assert.Contains(expected, warning);
    }

    [Theory]
    [InlineData("""[{"time":0},{"time":1,"rotation":[0,0]}]""", "keyframes[1].rotation")]
    [InlineData("""[{"time":0},{"time":0.5}]""", "keyframes[1].time")]
    [InlineData("""[{"time":0},{"time":0.5},{"time":0.5},{"time":1}]""", "keyframes[2].time")]
    [InlineData("""[{"time":0.5},{"time":1}]""", "keyframes[0].time")]
    [InlineData("""[{"time":0},{"time":0.9}]""", "keyframes[1].time")]
    [InlineData("""[{"time":0,"colour":1},{"time":1}]""", "keyframes[0]: 未知のキーです: colour")]
    public void AnimationErrors_CarryJsonPath(string keyframes, string expected)
    {
        var report = LoadAnimation(keyframes);
        var warning = Assert.Single(report.Warnings);
        Assert.Contains(expected, warning);
    }

    [Fact]
    public void AnimationDuration_CarriesJsonPath()
    {
        Write("animations", "x.json", """{"id":"t:x","duration":0,"keyframes":[{"time":0}]}""");
        var report = new LoadReport();
        new ModLoader(new BlockRegistry(), new ItemRegistry(), report, new BehaviorRegistry(), new AnimationRegistry()).LoadMods(_tmp);
        var warning = Assert.Single(report.Warnings);
        Assert.EndsWith("duration: duration は正の数である必要があります", warning);
    }

    [Theory]
    [InlineData("\"1\"", "duration: duration は数値である必要があります")]
    [InlineData("0", "duration: duration は正の数である必要があります")]
    [InlineData("-1", "duration: duration は正の数である必要があります")]
    [InlineData("1e39", "duration: duration が扱える範囲を超えています")]
    public void AnimationDuration_NamesTheActualProblem(string durationLiteral, string expected)
    {
        Write("animations", "x.json", "{\"id\":\"t:x\",\"duration\":" + durationLiteral + ",\"keyframes\":[{\"time\":0}]}");
        var report = new LoadReport();
        new ModLoader(new BlockRegistry(), new ItemRegistry(), report, new BehaviorRegistry(), new AnimationRegistry()).LoadMods(_tmp);
        var warning = Assert.Single(report.Warnings);
        Assert.EndsWith(expected, warning);
    }
}
