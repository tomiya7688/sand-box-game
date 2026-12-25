using SandBox.Core;
using Xunit;

namespace Core.Tests;

public class BehaviorReferenceTests : IDisposable
{
    private readonly string _tmp = Path.Combine(Path.GetTempPath(), "behref_" + Guid.NewGuid().ToString("N"));

    public void Dispose()
    {
        if (Directory.Exists(_tmp)) Directory.Delete(_tmp, true);
    }

    private void Write(string mod, string kind, string file, string json)
    {
        var dir = Path.Combine(_tmp, mod, kind);
        Directory.CreateDirectory(dir);
        File.WriteAllText(Path.Combine(dir, file), json);
    }

    private (LoadReport report, BehaviorRegistry behaviors) Load()
    {
        var report = new LoadReport();
        var behaviors = new BehaviorRegistry();
        new ModLoader(new BlockRegistry(), new ItemRegistry(), report, behaviors, new AnimationRegistry()).LoadMods(_tmp);
        return (report, behaviors);
    }

    private static string Def(string whenA) =>
        "{ \"id\": \"m:d\", \"initial\": \"a\", \"states\": {"
        + " \"a\": { \"transitions\": [ { \"when\": " + whenA + ", \"to\": \"b\" } ] },"
        + " \"b\": { \"transitions\": [] } } }";

    [Fact]
    public void MissingNeighborBlock_WarnsAndBecomesNever()
    {
        Write("m", "behaviors", "d.json", Def("{\"neighbor\":{\"dir\":\"east\",\"block\":\"t:nope\"}}"));
        var (report, behaviors) = Load();
        // 参照の警告に加え、b は条件が必ず偽の遷移しか無いので入れない状態として報告される（#278）
        var w = Assert.Single(report.Warnings, x => x.Contains("neighbor.block"));
        Assert.Contains("states.a.transitions[0]", w);
        Assert.Contains("t:nope", w);
        Assert.Contains(report.Warnings, x => x.Contains("状態 b は initial（a）からどの遷移でも入れません"));
        Assert.True(behaviors.TryGet("m:d", out var def));
        Assert.Equal(new NeverCondition(), def.States["a"].Transitions[0].When);
    }

    [Fact]
    public void MissingNeighborBlockInsideAllAndNot_IsReplaced()
    {
        Write("m", "behaviors", "d.json",
            Def("{\"all\":[{\"not\":{\"neighbor\":{\"dir\":\"east\",\"block\":\"t:nope\"}}},{\"timer\":3}]}"));
        var (report, behaviors) = Load();
        Assert.Single(report.Warnings);
        var def = behaviors.Get("m:d");
        var all = Assert.IsType<AllCondition>(def.States["a"].Transitions[0].When);
        Assert.Equal(2, all.Items.Count);
        var not = Assert.IsType<NotCondition>(all.Items[0]);
        Assert.Equal(new NeverCondition(), not.Inner);
        Assert.Equal(new TimerCondition(3), all.Items[1]);
    }

    [Fact]
    public void ExistingNeighborBlock_NoWarning()
    {
        // ブロックは名前順で後ろの mod にある
        Write("m", "behaviors", "d.json", Def("{\"neighbor\":{\"dir\":\"east\",\"block\":\"z:stone\"}}"));
        Write("z", "blocks", "stone.json", "{ \"id\": \"z:stone\", \"color\": [1,2,3] }");
        var (report, behaviors) = Load();
        Assert.Empty(report.Warnings);
        Assert.Equal(new NeighborCondition(NeighborDir.East, "z:stone", null),
            behaviors.Get("m:d").States["a"].Transitions[0].When);
    }

    [Fact]
    public void NeighborWithOnlyState_NotChecked()
    {
        Write("m", "behaviors", "d.json", Def("{\"neighbor\":{\"dir\":\"east\",\"state\":\"open\"}}"));
        var (report, _) = Load();
        Assert.Empty(report.Warnings);
    }

    [Fact]
    public void UnreachableState_Warns()
    {
        Write("m", "behaviors", "d.json",
            "{ \"id\": \"m:d\", \"initial\": \"a\", \"states\": {"
            + " \"a\": { \"transitions\": [ { \"when\": {\"timer\":1}, \"to\": \"b\" } ] },"
            + " \"b\": { \"transitions\": [] },"
            + " \"c\": { \"transitions\": [ { \"when\": {\"timer\":1}, \"to\": \"a\" } ] } } }");
        var (report, behaviors) = Load();
        var w = Assert.Single(report.Warnings);
        Assert.Contains("状態 c", w);
        Assert.Contains("initial（a）", w);
        Assert.True(behaviors.TryGet("m:d", out _));
    }

    [Fact]
    public void ReachableStates_NoWarning()
    {
        Write("m", "behaviors", "door.json",
            "{ \"id\": \"m:door\", \"initial\": \"closed\", \"states\": {"
            + " \"closed\": { \"transitions\": [ { \"when\": {\"player_interact\":true}, \"to\": \"opening\" } ] },"
            + " \"opening\": { \"transitions\": [ { \"when\": {\"timer\":1}, \"to\": \"open\" } ] },"
            + " \"open\": { \"transitions\": [ { \"when\": {\"player_interact\":true}, \"to\": \"closing\" } ] },"
            + " \"closing\": { \"transitions\": [ { \"when\": {\"timer\":1}, \"to\": \"closed\" } ] } } }");
        Write("m", "behaviors", "self.json",
            "{ \"id\": \"m:self\", \"initial\": \"a\", \"states\": {"
            + " \"a\": { \"transitions\": [ { \"when\": {\"timer\":1}, \"to\": \"a\" } ] } } }");
        Write("m", "behaviors", "solo.json",
            "{ \"id\": \"m:solo\", \"initial\": \"a\", \"states\": { \"a\": { \"transitions\": [] } } }");
        var (report, _) = Load();
        Assert.Empty(report.Warnings);
    }

    [Fact]
    public void MissingNeighborBlock_WarningNamesFile()
    {
        Write("m", "behaviors", "d.json", Def("{\"neighbor\":{\"dir\":\"east\",\"block\":\"t:nope\"}}"));
        var (report, _) = Load();
        var w = Assert.Single(report.Warnings, x => x.Contains("neighbor.block"));
        Assert.Contains("d.json", w);
    }

    [Fact]
    public void MissingAnimation_WarningNamesFile()
    {
        Write("m", "behaviors", "d.json",
            "{ \"id\": \"m:d\", \"initial\": \"a\", \"states\": {"
            + " \"a\": { \"animation\": \"nope\", \"transitions\": [] } } }");
        var (report, _) = Load();
        var w = Assert.Single(report.Warnings, x => x.Contains("animation が存在しない"));
        Assert.Contains("d.json", w);
    }

    [Fact]
    public void UnreachableState_WarningNamesFile()
    {
        Write("m", "behaviors", "d.json",
            "{ \"id\": \"m:d\", \"initial\": \"a\", \"states\": {"
            + " \"a\": { \"transitions\": [] }, \"b\": { \"transitions\": [] } } }");
        var (report, _) = Load();
        var w = Assert.Single(report.Warnings, x => x.Contains("入れません"));
        Assert.Contains("d.json", w);
    }
}
