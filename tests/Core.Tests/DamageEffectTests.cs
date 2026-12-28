using SandBox.Core;
using Xunit;

namespace Core.Tests;

// 体力を減らす作用 damage（#309 の最初の一歩）。ブロック ID はこのテスト専用の架空のもの。
public class DamageEffectTests
{
    private static readonly WorldPos P = new(4, 10, 4);
    private const string Click = "{\"player_interact\":true}";

    private static string Damage(int amount) => "{\"damage\":{\"stat\":\"health\",\"amount\":" + amount + "}}";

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
    public void DamageEffect_ParsesAmountFromJson()
    {
        var def = Parse(Machine(Click, Damage(3)));

        Assert.Equal(new[] { new DamageEffect("health", 3) }, def.States["done"].OnEnter);
    }

    [Fact]
    public void DamageEffect_OnInteract_ReducesActorHealth()
    {
        var rig = new Rig(Machine(Click, Damage(3)));
        rig.Place(P);
        var player = new PlayerState(new WorldPos(0, 0, 0), statDefs: StatTestSupport.Base);

        rig.Engine.Interact(P, player);
        rig.Engine.Tick();

        Assert.Equal(17, player.Stat("health"));
        Assert.False(player.IsDead);
    }

    [Fact]
    public void DamageEffect_ReducingHealthToZero_MakesActorDead()
    {
        var rig = new Rig(Machine(Click, Damage(3)));
        rig.Place(P);
        var player = new PlayerState(new WorldPos(0, 0, 0), statDefs: StatTestSupport.Base, savedStats: new Dictionary<string, int> { ["health"] = 3 });

        rig.Engine.Interact(P, player);
        rig.Engine.Tick();

        Assert.Equal(0, player.Stat("health"));
        Assert.True(player.IsDead);
        Assert.Equal(PlayerState.RespawnDelayTicks, player.RespawnCountdown);
    }
}
