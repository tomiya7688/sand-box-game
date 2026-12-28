using SandBox.Core;
using Xunit;

namespace Core.Tests;

// 空腹を回復する作用 restore_hunger（#310）。ブロック ID はこのテスト専用の架空のもの。
public class RestoreHungerEffectTests
{
    private static readonly WorldPos P = new(4, 10, 4);
    private const string Click = "{\"player_interact\":true}";

    private static string RestoreHunger(string amountJson) => "{\"restore_hunger\":{\"stat\":\"hunger\",\"amount\":" + amountJson + "}}";

    // idle -(when)-> done(on_enter) -(timer 1)-> idle
    private static string Machine(string when, params string[] onEnter) =>
        "{\"id\":\"zz:m\",\"initial\":\"idle\",\"states\":{"
        + "\"idle\":{\"transitions\":[{\"when\":" + when + ",\"to\":\"done\"}]},"
        + "\"done\":{\"on_enter\":[" + string.Join(",", onEnter) + "],"
        + "\"transitions\":[{\"when\":{\"timer\":1},\"to\":\"idle\"}]}}}";

    private static BehaviorDefinition Parse(string json)
    {
        var def = BehaviorJson.Parse(json, out var error);
        Assert.True(def is not null, error);
        return def!;
    }

    private sealed class Rig
    {
        public World World { get; }
        public ActiveBehaviorSet Active { get; } = new();
        public BehaviorEngine Engine { get; }
        public ushort Machine { get; }

        public Rig(string json)
        {
            var registry = new BlockRegistry();
            World = new World(registry);
            World.AddChunk(new Chunk(new ChunkPos(0, 0)));
            Machine = registry.Register(new BlockDefinition("zz:machine", true, new Color32(1, 2, 3), "zz:m"));
            Engine = new BehaviorEngine(World, new Dictionary<ushort, BehaviorDefinition> { [Machine] = Parse(json) }, Active, seed: 0);
        }

        public void Place(WorldPos pos)
        {
            World.SetBlock(pos, Machine);
            Active.Add(pos);
        }
    }

    [Fact]
    public void RestoreHungerEffect_ParsesAmountFromJson()
    {
        var def = Parse(Machine(Click, RestoreHunger("5")));

        Assert.Equal(new[] { new RestoreHungerEffect("hunger", 5) }, def.States["done"].OnEnter);
    }

    [Theory]
    [InlineData("0")]
    [InlineData("21")]
    [InlineData("\"5\"")]
    public void RestoreHungerEffect_RejectsInvalidAmount(string amountJson)
    {
        // 上限は mods/base/stats/hunger.json の max（20）から読む
        var def = BehaviorJson.Parse(Machine(Click, RestoreHunger(amountJson)), out var error, null, StatTestSupport.Base);

        Assert.Null(def);
        Assert.False(string.IsNullOrEmpty(error));
    }

    [Fact]
    public void RestoreHungerEffect_RejectsMissingAmount()
    {
        var def = BehaviorJson.Parse(Machine(Click, "{\"restore_hunger\":{}}"), out var error);

        Assert.Null(def);
        Assert.False(string.IsNullOrEmpty(error));
    }

    [Fact]
    public void RestoreHungerEffect_OnInteract_RaisesActorHunger()
    {
        var rig = new Rig(Machine(Click, RestoreHunger("5")));
        rig.Place(P);
        var player = new PlayerState(new WorldPos(0, 0, 0), statDefs: StatTestSupport.Base, savedStats: new Dictionary<string, int> { ["hunger"] = 10 });

        rig.Engine.Interact(P, player);
        rig.Engine.Tick();

        Assert.Equal(15, player.Stat("hunger"));
    }

    [Fact]
    public void RestoreHungerEffect_ClampsToMaxHunger()
    {
        var rig = new Rig(Machine(Click, RestoreHunger("5")));
        rig.Place(P);
        var player = new PlayerState(new WorldPos(0, 0, 0), statDefs: StatTestSupport.Base, savedStats: new Dictionary<string, int> { ["hunger"] = 19 });

        rig.Engine.Interact(P, player);
        rig.Engine.Tick();

        Assert.Equal(20, player.Stat("hunger"));
    }

    [Fact]
    public void RestoreHungerEffect_WithoutOperator_CancelsOnInteract()
    {
        var rig = new Rig(Machine(Click, RestoreHunger("5")));
        rig.Place(P);

        rig.Engine.Interact(P);
        rig.Engine.Tick();

        Assert.Equal("idle", rig.Engine.CurrentStateName(P));
    }

    [Fact]
    public void RestoreHungerEffect_WithoutOperator_CancelsOnTimer()
    {
        var rig = new Rig(Machine("{\"timer\":1}", RestoreHunger("5")));
        rig.Place(P);

        for (int i = 0; i < 3; i++) rig.Engine.Tick();

        Assert.Equal("idle", rig.Engine.CurrentStateName(P));
    }
}
