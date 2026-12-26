using SandBox.Core;
using Xunit;

namespace Core.Tests;

public class BehaviorConditionBoundaryTests
{
    private static readonly Color32 Gray = new(128, 128, 128);

    // 作用だけを持つ定義を、ワールドを持たずに組み立てる（エンジンの検証だけを見るため）。
    private static void BuildEngine(BehaviorDefinition def)
    {
        var reg = new BlockRegistry();
        var id = reg.Register(new BlockDefinition(def.Id + "_block", true, Gray, def.Id));
        _ = new BehaviorEngine(new World(reg), new Dictionary<ushort, BehaviorDefinition> { [id] = def },
            new ActiveBehaviorSet(), seed: 0);
    }

    [Fact]
    public void EngineConstructor_RejectsTimerZero()
    {
        var def = new BehaviorDefinition("test:t0", "a", new Dictionary<string, StateDefinition>
        {
            ["a"] = new(null, null, new[] { new Transition(new TimerCondition(0), "a") }),
        });
        Assert.ThrowsAny<ArgumentException>(() => BuildEngine(def));
    }

    [Fact]
    public void EngineConstructor_RejectsTimerAbove72000()
    {
        var def = new BehaviorDefinition("test:t72001", "a", new Dictionary<string, StateDefinition>
        {
            ["a"] = new(null, null, new[] { new Transition(new TimerCondition(72001), "a") }),
        });
        Assert.ThrowsAny<ArgumentException>(() => BuildEngine(def));
    }

    [Fact]
    public void EngineConstructor_RejectsEmptyAllCondition_AsLoaderDoes()
    {
        var def = new BehaviorDefinition("test:all0", "a", new Dictionary<string, StateDefinition>
        {
            ["a"] = new(null, null, new[] { new Transition(new AllCondition(Array.Empty<Condition>()), "a") }),
        });
        Assert.ThrowsAny<ArgumentException>(() => BuildEngine(def));
    }

    [Fact]
    public void EngineConstructor_RejectsEmptyAnyCondition_AsLoaderDoes()
    {
        var def = new BehaviorDefinition("test:any0", "a", new Dictionary<string, StateDefinition>
        {
            ["a"] = new(null, null, new[] { new Transition(new AnyCondition(Array.Empty<Condition>()), "a") }),
        });
        Assert.ThrowsAny<ArgumentException>(() => BuildEngine(def));
    }
}
