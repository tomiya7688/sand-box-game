using SandBox.Core;
using Xunit;

namespace Core.Tests;

public class OnEnterJsonTests : IDisposable
{
    private readonly string _tmp = Path.Combine(Path.GetTempPath(), "onenter_" + Guid.NewGuid().ToString("N"));

    public void Dispose()
    {
        if (Directory.Exists(_tmp)) Directory.Delete(_tmp, true);
    }

    private (LoadReport report, BehaviorRegistry behaviors) LoadState(string onEnterValue)
    {
        var dir = Path.Combine(_tmp, "m", "behaviors");
        Directory.CreateDirectory(dir);
        var json = "{\"id\":\"m:x\",\"initial\":\"s\",\"states\":{\"s\":{\"on_enter\":" + onEnterValue + "}}}";
        File.WriteAllText(Path.Combine(dir, "x.json"), json);
        // push.fill / retract.clear が指すブロックを用意する（無いと参照解決で警告される）
        var blocks = Path.Combine(_tmp, "base", "blocks");
        Directory.CreateDirectory(blocks);
        File.WriteAllText(Path.Combine(blocks, "head.json"), "{ \"id\": \"base:piston_head\", \"color\": [1,2,3] }");
        var report = new LoadReport();
        var behaviors = new BehaviorRegistry();
        new ModLoader(new BlockRegistry(), new ItemRegistry(), report, behaviors).LoadMods(_tmp);
        return (report, behaviors);
    }

    [Fact]
    public void Push_ParsesAllFields()
    {
        var (report, behaviors) = LoadState("[{\"push\":{\"dir\":\"front\",\"limit\":12,\"fill\":\"base:piston_head\",\"ticks\":2}}]");
        Assert.Empty(report.Warnings);
        var effects = behaviors.Get("m:x").States["s"].OnEnter;
        var only = Assert.Single(effects);
        Assert.Equal(new PushEffect(NeighborDir.Front, 12, "base:piston_head", 2), only);
    }

    [Fact]
    public void Retract_ParsesAllFields()
    {
        var (report, behaviors) = LoadState("[{\"retract\":{\"dir\":\"east\",\"clear\":\"base:piston_head\",\"pull\":1,\"ticks\":3}}]");
        Assert.Empty(report.Warnings);
        var only = Assert.Single(behaviors.Get("m:x").States["s"].OnEnter);
        Assert.Equal(new RetractEffect(NeighborDir.East, "base:piston_head", 1, 3), only);
    }

    [Fact]
    public void Push_TicksAtMax_Loads()
    {
        // 上限 EffectLimits.MaxTicks（20）ちょうどは受理する（21 の拒否とペアで境界を固定する）。
        var (report, behaviors) = LoadState("[{\"push\":{\"dir\":\"front\",\"limit\":1,\"ticks\":20}}]");
        Assert.Empty(report.Warnings);
        var only = Assert.Single(behaviors.Get("m:x").States["s"].OnEnter);
        Assert.Equal(new PushEffect(NeighborDir.Front, 1, null, EffectLimits.MaxTicks), only);
    }

    [Fact]
    public void Retract_TicksAtMax_Loads()
    {
        var (report, behaviors) = LoadState("[{\"retract\":{\"dir\":\"east\",\"pull\":1,\"ticks\":20}}]");
        Assert.Empty(report.Warnings);
        var only = Assert.Single(behaviors.Get("m:x").States["s"].OnEnter);
        Assert.Equal(new RetractEffect(NeighborDir.East, null, 1, EffectLimits.MaxTicks), only);
    }

    [Fact]
    public void Retract_TicksOverMax_Rejected()
    {
        var (report, behaviors) = LoadState("[{\"retract\":{\"dir\":\"east\",\"pull\":1,\"ticks\":21}}]");
        var warning = Assert.Single(report.Warnings);
        Assert.Contains("states.s.on_enter[0].retract.ticks", warning);
        Assert.False(behaviors.TryGet("m:x", out _));
    }

    [Fact]
    public void Retract_PullDefaultsToZero()
    {
        var (report, behaviors) = LoadState("[{\"retract\":{\"dir\":\"east\",\"ticks\":3}}]");
        // clear も pull も無い retract は何もしないので警告する（#149）。既定値 0 で読むこと自体は変えない
        Assert.Contains("何もしません", Assert.Single(report.Warnings));
        var retract = Assert.IsType<RetractEffect>(Assert.Single(behaviors.Get("m:x").States["s"].OnEnter));
        Assert.Equal(0, retract.Pull);
        Assert.Null(retract.Clear);
    }

    [Fact]
    public void OnEnter_Absent_IsEmpty()
    {
        var dir = Path.Combine(_tmp, "m", "behaviors");
        Directory.CreateDirectory(dir);
        File.WriteAllText(Path.Combine(dir, "x.json"), "{\"id\":\"m:x\",\"initial\":\"s\",\"states\":{\"s\":{}}}");
        var report = new LoadReport();
        var behaviors = new BehaviorRegistry();
        new ModLoader(new BlockRegistry(), new ItemRegistry(), report, behaviors).LoadMods(_tmp);
        Assert.Empty(report.Warnings);
        Assert.Empty(behaviors.Get("m:x").States["s"].OnEnter);
    }

    [Theory]
    [InlineData("[{\"push\":{\"dir\":\"front\",\"limit\":0,\"ticks\":1}}]", "states.s.on_enter[0].push.limit: 1〜12 の整数である必要があります", true)]
    [InlineData("[{\"push\":{\"dir\":\"front\",\"limit\":13,\"ticks\":1}}]", "states.s.on_enter[0].push.limit", false)]
    [InlineData("[{\"push\":{\"dir\":\"front\",\"limit\":1,\"ticks\":0}}]", "states.s.on_enter[0].push.ticks", false)]
    [InlineData("[{\"push\":{\"dir\":\"front\",\"limit\":1,\"ticks\":21}}]", "states.s.on_enter[0].push.ticks", false)]
    [InlineData("[{\"push\":{\"dir\":\"sideways\",\"limit\":1,\"ticks\":1}}]", "states.s.on_enter[0].push.dir", false)]
    [InlineData("[{\"retract\":{\"dir\":\"east\",\"pull\":2,\"ticks\":1}}]", "states.s.on_enter[0].retract.pull", false)]
    [InlineData("[{\"push\":{\"dir\":\"front\",\"limit\":1,\"ticks\":1,\"fill\":\"Bad\"}}]", "states.s.on_enter[0].push.fill", false)]
    [InlineData("[{\"push\":{\"dir\":\"front\",\"limit\":1,\"ticks\":1,\"colour\":1}}]", "states.s.on_enter[0].push: 未知のキーです: colour", false)]
    [InlineData("[{\"push\":{\"dir\":\"front\",\"limit\":1,\"ticks\":1},\"retract\":{\"dir\":\"east\",\"ticks\":1}}]", "states.s.on_enter[0]", false)]
    [InlineData("{}", "states.s.on_enter", false)]
    [InlineData("[{\"push\":{\"dir\":\"front\",\"ticks\":1}}]", "states.s.on_enter[0].push.limit", false)]
    public void OnEnter_Errors_CarryPath(string onEnter, string expected, bool exact)
    {
        var (report, behaviors) = LoadState(onEnter);
        var warning = Assert.Single(report.Warnings);
        if (exact) Assert.EndsWith(expected, warning);
        else Assert.Contains(expected, warning);
        Assert.False(behaviors.TryGet("m:x", out _));
    }
}
