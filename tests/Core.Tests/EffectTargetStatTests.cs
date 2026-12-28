using SandBox.Core;
using Xunit;

namespace Core.Tests;

// damage / restore_hunger が名指す数値（stat）は行動定義の JSON で決まる。C# には数値の名前を書かない。
// ブロック ID はこのテスト専用の架空のもの。
public class EffectTargetStatTests
{
    private static readonly WorldPos P = new(4, 10, 4);
    private const string Click = "{\"player_interact\":true}";

    // idle -(when)-> done(on_enter) -(timer 1)-> idle
    private static string Machine(string when, params string[] onEnter) =>
        "{\"id\":\"zz:m\",\"initial\":\"idle\",\"states\":{"
        + "\"idle\":{\"transitions\":[{\"when\":" + when + ",\"to\":\"done\"}]},"
        + "\"done\":{\"on_enter\":[" + string.Join(",", onEnter) + "],"
        + "\"transitions\":[{\"when\":{\"timer\":1},\"to\":\"idle\"}]}}}";

    private static string Damage(string stat, int amount) =>
        "{\"damage\":{\"stat\":\"" + stat + "\",\"amount\":" + amount + "}}";

    private static string Restore(string stat, int amount) =>
        "{\"restore_hunger\":{\"stat\":\"" + stat + "\",\"amount\":" + amount + "}}";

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
            var def = BehaviorJson.Parse(json, out var error);
            Assert.True(def is not null, error);
            Engine = new BehaviorEngine(World, new Dictionary<ushort, BehaviorDefinition> { [Machine] = def! }, Active, seed: 0);
        }

        public void Place(WorldPos pos)
        {
            World.SetBlock(pos, Machine);
            Active.Add(pos);
        }
    }

    [Fact]
    public void Damage_NamedHungerStat_LowersHungerAndLeavesHealth()
    {
        var rig = new Rig(Machine(Click, Damage("hunger", 3)));
        rig.Place(P);
        var player = new PlayerState(new WorldPos(0, 0, 0), statDefs: StatTestSupport.Base);

        rig.Engine.Interact(P, player);
        rig.Engine.Tick();

        Assert.Equal(17, player.Stat("hunger"));
        Assert.Equal(20, player.Stat("health"));
    }

    [Fact]
    public void RestoreHunger_NamedHealthStat_RaisesHealthAndLeavesHunger()
    {
        var rig = new Rig(Machine(Click, Restore("health", 3)));
        rig.Place(P);
        var player = new PlayerState(new WorldPos(0, 0, 0), statDefs: StatTestSupport.Base, savedStats: new Dictionary<string, int> { ["health"] = 5, ["hunger"] = 10 });

        rig.Engine.Interact(P, player);
        rig.Engine.Tick();

        Assert.Equal(8, player.Stat("health"));
        Assert.Equal(10, player.Stat("hunger"));
    }

    [Fact]
    public void Damage_WithoutStat_IsRejected()
    {
        var def = BehaviorJson.Parse(Machine(Click, "{\"damage\":{\"amount\":3}}"), out var error);

        Assert.Null(def);
        Assert.Contains("stat", error);
    }

    [Fact]
    public void RestoreHunger_WithoutStat_IsRejected()
    {
        var def = BehaviorJson.Parse(Machine(Click, "{\"restore_hunger\":{\"amount\":3}}"), out var error);

        Assert.Null(def);
        Assert.Contains("stat", error);
    }

    [Fact]
    public void Damage_UnknownStatInRegistry_IsRejected()
    {
        var def = BehaviorJson.Parse(Machine(Click, Damage("oxygen", 3)), out var error, null, StatTestSupport.Base);

        Assert.Null(def);
        Assert.Contains("oxygen", error);
    }
}
