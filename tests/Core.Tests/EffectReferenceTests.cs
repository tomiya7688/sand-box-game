using SandBox.Core;
using Xunit;

namespace Core.Tests;

public class EffectReferenceTests : IDisposable
{
    private readonly string _tmp = Path.Combine(Path.GetTempPath(), "effref_" + Guid.NewGuid().ToString("N"));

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

    private static string Behavior(string onEnter) =>
        "{ \"id\": \"m:d\", \"initial\": \"extending\", \"states\": {"
        + " \"extending\": { \"transitions\": [], \"on_enter\": [ " + onEnter + " ] } } }";

    [Fact]
    public void MissingFill_WarnsAndBecomesNull()
    {
        Write("m", "behaviors", "d.json",
            Behavior("{\"push\":{\"dir\":\"front\",\"limit\":12,\"fill\":\"t:nope\",\"ticks\":2}}"));
        var (report, behaviors) = Load();
        var w = Assert.Single(report.Warnings);
        Assert.Contains("states.extending.on_enter[0].push.fill", w);
        Assert.Contains("t:nope", w);
        Assert.True(behaviors.TryGet("m:d", out var def));
        var push = Assert.IsType<PushEffect>(Assert.Single(def.States["extending"].OnEnter));
        Assert.Null(push.Fill);
        Assert.Equal(NeighborDir.Front, push.Dir);
        Assert.Equal(12, push.Limit);
        Assert.Equal(2, push.Ticks);
    }

    [Fact]
    public void MissingClear_WarnsAndBecomesNull()
    {
        Write("m", "behaviors", "d.json",
            Behavior("{\"retract\":{\"dir\":\"east\",\"clear\":\"t:nope\",\"pull\":1,\"ticks\":3}}"));
        var (report, behaviors) = Load();
        var w = Assert.Single(report.Warnings);
        Assert.Contains("states.extending.on_enter[0].retract.clear", w);
        Assert.Contains("t:nope", w);
        Assert.True(behaviors.TryGet("m:d", out var def));
        var retract = Assert.IsType<RetractEffect>(Assert.Single(def.States["extending"].OnEnter));
        Assert.Null(retract.Clear);
        Assert.Equal(NeighborDir.East, retract.Dir);
        Assert.Equal(1, retract.Pull);
        Assert.Equal(3, retract.Ticks);
    }

    [Fact]
    public void ExistingFillAndClear_NoWarning()
    {
        // ブロックは名前順で後ろの mod にある
        Write("a", "behaviors", "d.json",
            Behavior("{\"push\":{\"dir\":\"front\",\"limit\":12,\"fill\":\"z:piston_head\",\"ticks\":2}},"
                   + "{\"retract\":{\"dir\":\"east\",\"clear\":\"z:piston_head\",\"pull\":1,\"ticks\":3}}"));
        Write("z", "blocks", "head.json", "{ \"id\": \"z:piston_head\", \"color\": [1,2,3] }");
        var (report, behaviors) = Load();
        Assert.Empty(report.Warnings);
        var effects = behaviors.Get("m:d").States["extending"].OnEnter;
        Assert.Equal(2, effects.Count);
        Assert.Equal(new PushEffect(NeighborDir.Front, 12, "z:piston_head", 2), effects[0]);
        Assert.Equal(new RetractEffect(NeighborDir.East, "z:piston_head", 1, 3), effects[1]);
    }
}
