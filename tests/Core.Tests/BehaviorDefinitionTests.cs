using SandBox.Core;

namespace Core.Tests;

public class BehaviorDefinitionTests : IDisposable
{
    private readonly string _tmp = Path.Combine(Path.GetTempPath(), "behavior_" + Guid.NewGuid().ToString("N"));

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

    [Fact]
    public void Door_Loads_WithStatesAndTransitions()
    {
        var report = new LoadReport();
        var behaviors = new BehaviorRegistry();
        new ModLoader(new BlockRegistry(), new ItemRegistry(), report, behaviors).LoadMods(TestPaths.ModsRoot);
        var door = behaviors.Get("base:door");
        Assert.Equal("closed", door.Initial);
        Assert.Equal(4, door.States.Count);
        Assert.IsType<PlayerInteractCondition>(door.States["closed"].Transitions[0].When);
        var timer = Assert.IsType<TimerCondition>(door.States["opening"].Transitions[0].When);
        Assert.Equal(20, timer.Ticks);
        Assert.Equal("open", door.States["opening"].Transitions[0].To);
        Assert.Equal("base:door_open", door.States["opening"].Animation);
        Assert.Null(door.States["closed"].Animation);
        Assert.Empty(report.Warnings);
    }

    [Theory]
    [InlineData("bad:dangling")]
    [InlineData("bad:signal16")]
    [InlineData("bad:state_signal16")]
    [InlineData("bad:multi_key")]
    [InlineData("bad:timer0")]
    [InlineData("bad:initial_missing")]
    [InlineData("bad:nested_bad")]
    [InlineData("bad:unknown_keys")]
    public void InvalidDefinition_IsDroppedWithWarning(string id)
    {
        var report = new LoadReport();
        var behaviors = new BehaviorRegistry();
        new ModLoader(new BlockRegistry(), new ItemRegistry(), report, behaviors).LoadMods(TestPaths.ModsRootBadBehavior);
        Assert.False(behaviors.TryGet(id, out _));
        var file = id.Split(':')[1] + ".json";
        Assert.Contains(report.Warnings, w => w.Contains(file));
    }

    [Fact]
    public void BrokenJson_DoesNotBreakLoading_AndValidSiblingLoads()
    {
        var report = new LoadReport();
        var behaviors = new BehaviorRegistry();
        new ModLoader(new BlockRegistry(), new ItemRegistry(), report, behaviors).LoadMods(TestPaths.ModsRootBadBehavior);
        Assert.Contains(report.Warnings, w => w.Contains("broken.json"));
        Assert.True(behaviors.TryGet("bad:ok", out var ok));
        var all = Assert.IsType<AllCondition>(ok.States["a"].Transitions[0].When);
        Assert.Equal(2, all.Items.Count);
        var any = Assert.IsType<AnyCondition>(all.Items[1]);
        Assert.IsType<SignalAtLeastCondition>(any.Items[0]);
        Assert.Equal(15, ok.States["a"].Signal);
    }

    [Fact]
    public void LoneSurrogateEscape_WarnsWithoutThrowing()
    {
        Write("behaviors", "s.json", "{ \"id\": \"m:\\ud800\", \"initial\": \"a\", \"states\": { \"a\": { \"transitions\": [] } } }");
        var report = new LoadReport();
        var behaviors = new BehaviorRegistry();
        new ModLoader(new BlockRegistry(), new ItemRegistry(), report, behaviors).LoadMods(_tmp);
        Assert.Equal(0, behaviors.Count);
        Assert.NotEmpty(report.Warnings);
    }

    [Fact]
    public void BlockReferencingMissingBehavior_KeepsBlockWithNullBehavior()
    {
        Write("blocks", "b.json", "{ \"id\": \"m:b\", \"color\": [1,2,3], \"behavior\": \"m:nothing\" }");
        var report = new LoadReport();
        var blocks = new BlockRegistry();
        new ModLoader(blocks, new ItemRegistry(), report, new BehaviorRegistry()).LoadMods(_tmp);
        Assert.Null(blocks.Get(blocks.IdOf("m:b")).Behavior);
        Assert.Single(report.Warnings);
    }

    [Fact]
    public void BlockReferencingExistingBehavior_KeepsBehaviorId()
    {
        Write("blocks", "b.json", "{ \"id\": \"m:b\", \"color\": [1,2,3], \"behavior\": \"m:d\" }");
        Write("behaviors", "d.json", "{ \"id\": \"m:d\", \"initial\": \"a\", \"states\": { \"a\": { \"transitions\": [] } } }");
        var report = new LoadReport();
        var blocks = new BlockRegistry();
        new ModLoader(blocks, new ItemRegistry(), report, new BehaviorRegistry()).LoadMods(_tmp);
        Assert.Equal("m:d", blocks.Get(blocks.IdOf("m:b")).Behavior);
        // 効果の無い行動定義は登録したまま、効果が無いと警告する（#116）
        Assert.Contains("効果が無い", Assert.Single(report.Warnings));
    }

    [Fact]
    public void BlockWithNonStringBehavior_IsDroppedWithWarning()
    {
        Write("blocks", "b.json", "{ \"id\": \"m:b\", \"color\": [1,2,3], \"behavior\": 5 }");
        var report = new LoadReport();
        var blocks = new BlockRegistry();
        new ModLoader(blocks, new ItemRegistry(), report, new BehaviorRegistry()).LoadMods(_tmp);
        Assert.False(blocks.TryIdOf("m:b", out _));
        Assert.NotEmpty(report.Warnings);
    }

    [Fact]
    public void ThreeArgumentConstructor_StillLoadsBehaviorsAndBlocks()
    {
        Write("blocks", "b.json", "{ \"id\": \"m:b\", \"color\": [1,2,3], \"behavior\": \"m:d\" }");
        Write("behaviors", "d.json", "{ \"id\": \"m:d\", \"initial\": \"a\", \"states\": { \"a\": { \"transitions\": [] } } }");
        var report = new LoadReport();
        var blocks = new BlockRegistry();
        new ModLoader(blocks, new ItemRegistry(), report).LoadMods(_tmp);
        Assert.Equal("m:d", blocks.Get(blocks.IdOf("m:b")).Behavior);
        Assert.Contains("効果が無い", Assert.Single(report.Warnings));
    }

    [Fact]
    public void DuplicateBehaviorId_SecondIsDroppedWithWarning()
    {
        var def = "{ \"id\": \"m:d\", \"initial\": \"a\", \"states\": { \"a\": { \"transitions\": [] } } }";
        Write("behaviors", "a.json", def);
        Write("behaviors", "b.json", def);
        var report = new LoadReport();
        var behaviors = new BehaviorRegistry();
        new ModLoader(new BlockRegistry(), new ItemRegistry(), report, behaviors).LoadMods(_tmp);
        Assert.Equal(1, behaviors.Count);
        Assert.Single(report.Warnings);
    }

    [Fact]
    public void DuplicateStateName_IsRejectedWithReason()
    {
        Write("behaviors", "dup.json",
            "{ \"id\": \"m:d\", \"initial\": \"a\", \"states\": { " +
            "\"a\": { \"transitions\": [ { \"to\": \"b\", \"when\": { \"timer\": 5 } } ] }, " +
            "\"a\": {} } }");
        var report = new LoadReport();
        var behaviors = new BehaviorRegistry();
        new ModLoader(new BlockRegistry(), new ItemRegistry(), report, behaviors).LoadMods(_tmp);
        Assert.False(behaviors.TryGet("m:d", out _));
        Assert.Contains(report.Warnings, w => w.Contains("dup.json") && w.Contains("重複"));
    }
}
