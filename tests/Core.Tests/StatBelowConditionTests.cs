using SandBox.Core;
using Xunit;

namespace Core.Tests;

// 条件 stat_below: {"stat_below": {"hunger": N}} は、操作者の stat が N より小さいとき真。ブロック ID はこのテスト専用の架空のもの。
public class StatBelowConditionTests
{
    private static readonly WorldPos P = new(4, 10, 4);

    // idle -(when)-> done -(timer 1)-> idle。when は右クリックと stat_below を組み合わせる。
    private static string Machine(string when) =>
        "{\"id\":\"zz:m\",\"initial\":\"idle\",\"states\":{"
        + "\"idle\":{\"transitions\":[{\"when\":" + when + ",\"to\":\"done\"}]},"
        + "\"done\":{\"transitions\":[{\"when\":{\"timer\":1},\"to\":\"idle\"}]}}}";

    private const string HungerBelow20 =
        "{\"all\":[{\"player_interact\":true},{\"stat_below\":{\"hunger\":20}}]}";

    private static string Run(int hunger)
    {
        var def = BehaviorJson.Parse(Machine(HungerBelow20), out var error);
        Assert.True(def is not null, error);

        var registry = new BlockRegistry();
        var world = new World(registry);
        world.AddChunk(new Chunk(new ChunkPos(0, 0)));
        var machine = registry.Register(new BlockDefinition("zz:machine", true, new Color32(1, 2, 3), "zz:m"));
        var active = new ActiveBehaviorSet();
        var engine = new BehaviorEngine(world, new Dictionary<ushort, BehaviorDefinition> { [machine] = def! }, active, seed: 0);
        world.SetBlock(P, machine);
        active.Add(P);

        var player = new PlayerState(new WorldPos(0, 0, 0), hunger: hunger);
        engine.Interact(P, player);
        engine.Tick();
        return engine.CurrentStateName(P)!;
    }

    [Fact]
    public void StatBelow_IsTrueWhenHungerIsBelowValue()
    {
        Assert.Equal("done", Run(19));
    }

    [Fact]
    public void StatBelow_IsFalseWhenHungerEqualsValue()
    {
        Assert.Equal("idle", Run(20));
    }

    [Fact]
    public void StatBelow_RejectsUnknownStatAtLoad_WithStatNameInError()
    {
        var def = BehaviorJson.Parse(Machine("{\"stat_below\":{\"stamina\":20}}"), out var error);

        Assert.Null(def);
        Assert.Contains("stamina", error);
    }
}
