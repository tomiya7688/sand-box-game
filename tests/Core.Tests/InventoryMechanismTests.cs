using SandBox.Core;
using Xunit;

namespace Core.Tests;

// 持ち物の条件 has と作用 take / give（#308）。ID はこのテスト専用の架空のもの。
public class InventoryMechanismTests
{
    private const string Log = "zz:log";
    private const string Plank = "zz:plank";
    private const string Nail = "zz:nail";
    private static readonly WorldPos P = new(4, 10, 4);
    private const string Click = "{\"player_interact\":true}";

    private static string Has(string item, int count) => "{\"has\":{\"item\":\"" + item + "\",\"count\":" + count + "}}";
    private static string Take(string item, int count) => "{\"take\":{\"item\":\"" + item + "\",\"count\":" + count + "}}";
    private static string Give(string item, int count) => "{\"give\":{\"item\":\"" + item + "\",\"count\":" + count + "}}";

    // idle -(when)-> done(on_enter) -(timer 1)-> idle
    private static string Machine(string when, params string[] onEnter) =>
        "{\"id\":\"zz:m\",\"initial\":\"idle\",\"states\":{"
        + "\"idle\":{\"transitions\":[{\"when\":" + when + ",\"to\":\"done\"}]},"
        + "\"done\":{\"on_enter\":[" + string.Join(",", onEnter) + "],"
        + "\"transitions\":[{\"when\":{\"timer\":1},\"to\":\"idle\"}]}}}";

    private static string Craft() => Machine(
        "{\"all\":[" + Click + "," + Has(Log, 1) + "]}", Take(Log, 1), Give(Plank, 4));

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
        public ushort Pusher { get; }

        public Rig(string json, string? pusherJson = null)
        {
            var registry = new BlockRegistry();
            World = new World(registry);
            World.AddChunk(new Chunk(new ChunkPos(0, 0)));
            var map = new Dictionary<ushort, BehaviorDefinition>();
            Machine = registry.Register(new BlockDefinition("zz:machine", true, new Color32(1, 2, 3), "zz:m"));
            map[Machine] = Parse(json);
            if (pusherJson is not null)
            {
                Pusher = registry.Register(new BlockDefinition("zz:pusher", true, new Color32(1, 2, 3), "zz:p"));
                map[Pusher] = Parse(pusherJson);
            }
            Engine = new BehaviorEngine(World, map, Active, seed: 0);
        }

        public void Place(WorldPos pos, ushort? id = null)
        {
            World.SetBlock(pos, id ?? Machine);
            Active.Add(pos);
        }

        public string StateAt(WorldPos pos) => Engine.CurrentStateName(pos)!;
    }

    private static PlayerState Player(int logs = 0)
    {
        var player = new PlayerState(new WorldPos(0, 0, 0), statDefs: StatTestSupport.Base);
        if (logs > 0) player.Add(Log, logs);
        return player;
    }

    private static Rig Clicked(string json, PlayerState? player)
    {
        var rig = new Rig(json);
        rig.Place(P);
        rig.Engine.Interact(P, player);
        rig.Engine.Tick();
        return rig;
    }

    [Fact]
    public void InventoryCondition_ParsesHas()
    {
        var def = Parse(Machine(Has(Log, 9999)));
        Assert.Equal(new HasItemCondition(Log, 9999), def.States["idle"].Transitions[0].When);
    }

    [Theory]
    [InlineData("{\"has\":{\"item\":\"zz:log\"}}")]
    [InlineData("{\"has\":{\"count\":1}}")]
    [InlineData("{\"has\":{\"item\":\"zz:log\",\"count\":0}}")]
    [InlineData("{\"has\":{\"item\":\"zz:log\",\"count\":10000}}")]
    [InlineData("{\"has\":{\"item\":\"bad id\",\"count\":1}}")]
    [InlineData("{\"has\":{\"item\":\"zz:log\",\"count\":1,\"x\":1}}")]
    [InlineData("{\"has\":1}")]
    public void InventoryCondition_RejectsBadForms(string when)
    {
        Assert.Null(BehaviorJson.Parse(Machine(when), out var error));
        Assert.Contains("has", error);
    }

    [Theory]
    [InlineData(1, "idle")]
    [InlineData(2, "done")]
    [InlineData(3, "done")]
    public void InventoryCondition_ComparesCount(int logs, string expected)
    {
        var rig = Clicked(Machine("{\"all\":[" + Click + "," + Has(Log, 2) + "]}"), Player(logs));
        Assert.Equal(expected, rig.StateAt(P));
    }

    [Theory]
    [InlineData("{\"has\":{\"item\":\"zz:log\",\"count\":1}}")]
    [InlineData("{\"not\":{\"has\":{\"item\":\"zz:log\",\"count\":1}}}")]
    public void InventoryCondition_WithoutActorIsSkipped(string has)
    {
        // タイマーだけで評価される遷移と、操作者なしの右クリックの両方
        var rig = new Rig(Machine("{\"any\":[{\"timer\":1}," + has + "]}"));
        rig.Place(P);
        rig.Engine.Tick();
        rig.Engine.Interact(P);
        rig.Engine.Tick();
        Assert.Equal("idle", rig.StateAt(P));
    }

    [Fact]
    public void InventoryEffect_ParsesTakeAndGive()
    {
        var def = Parse(Craft());
        Assert.Equal(new StateEffect[] { new TakeEffect(Log, 1), new GiveEffect(Plank, 4) }, def.States["done"].OnEnter);
    }

    [Theory]
    [InlineData("{\"take\":{\"item\":\"zz:log\"}}")]
    [InlineData("{\"take\":{\"item\":\"zz:log\",\"count\":0}}")]
    [InlineData("{\"give\":{\"item\":\"zz:log\",\"count\":10000}}")]
    [InlineData("{\"give\":{\"count\":1}}")]
    [InlineData("{\"give\":{\"item\":\"zz:log\",\"count\":1,\"x\":1}}")]
    [InlineData("{\"take\":{\"item\":\"zz:log\",\"count\":1},\"give\":{\"item\":\"zz:log\",\"count\":1}}")]
    public void InventoryEffect_RejectsBadForms(string effect)
    {
        Assert.Null(BehaviorJson.Parse(Machine(Click, effect), out var error));
        Assert.Contains("on_enter", error);
    }

    [Fact]
    public void InventoryEffect_CraftTakesOneGivesFour_OncePerClick()
    {
        var player = Player(2);
        var rig = Clicked(Craft(), player);
        for (int i = 0; i < 5; i++) rig.Engine.Tick();
        Assert.Equal(1, player.Count(Log));
        Assert.Equal(4, player.Count(Plank));
    }

    [Fact]
    public void InventoryEffect_ShortSecondTake_ChangesNothing()
    {
        var player = Player(1);
        var rig = Clicked(Machine(Click, Give(Plank, 1), Take(Log, 1), Take(Log, 1)), player);
        Assert.Equal("idle", rig.StateAt(P));
        Assert.Equal(1, player.Count(Log));
        Assert.Equal(0, player.Count(Plank));
    }

    [Fact]
    public void InventoryEffect_BlockedPush_ChangesNothing()
    {
        var player = Player(1);
        var rig = new Rig(Machine(Click, Take(Log, 1), "{\"push\":{\"dir\":\"up\",\"limit\":1,\"ticks\":1}}"));
        rig.Place(P);
        rig.World.SetBlock(new WorldPos(4, 11, 4), rig.Machine);
        rig.World.SetBlock(new WorldPos(4, 12, 4), rig.Machine);
        rig.Engine.Interact(P, player);
        rig.Engine.Tick();
        Assert.Equal("idle", rig.StateAt(P));
        Assert.Equal(1, player.Count(Log));
    }

    [Fact]
    public void InventoryEffect_WithoutActorIsSkipped()
    {
        var rig = Clicked(Machine(Click, Give(Plank, 1)), null);
        Assert.Equal("idle", rig.StateAt(P));
    }

    [Fact]
    public void InventoryEffect_ReloadedClickHasNoActor()
    {
        var player = Player();
        var rig = new Rig(Machine(Click, Give(Plank, 1)));
        rig.Place(P);
        rig.World.GetChunk(P.Chunk)!.SetBehaviorState(P.LocalX, P.Y, P.LocalZ, new BlockBehaviorState("idle", 0, true, 0));
        rig.Engine.Tick();
        Assert.Equal("idle", rig.StateAt(P));
        Assert.Equal(0, player.Count(Plank));
    }

    [Fact]
    public void InventoryEffect_TwoClicksOneLog_FirstInWorldOrderWins()
    {
        var player = Player(1);
        var rig = new Rig(Craft());
        var first = new WorldPos(2, 10, 4);
        var second = new WorldPos(6, 10, 4);
        rig.Place(second);
        rig.Place(first);
        rig.Engine.Interact(second, player);
        rig.Engine.Interact(first, player);
        rig.Engine.Tick();
        Assert.Equal("done", rig.StateAt(first));
        Assert.Equal("idle", rig.StateAt(second));
        Assert.Equal(4, player.Count(Plank));
    }

    [Fact]
    public void InventoryEffect_FirstClickerWins()
    {
        var a = Player();
        var b = Player();
        var rig = new Rig(Machine(Click, Give(Plank, 1)));
        rig.Place(P);
        rig.Engine.Interact(P, a);
        rig.Engine.Interact(P, b);
        rig.Engine.Tick();
        Assert.Equal(1, a.Count(Plank));
        Assert.Equal(0, b.Count(Plank));
    }

    [Fact]
    public void InventoryEffect_ClickOnMovedBlockKeepsActor()
    {
        var player = Player();
        const string pusher = "{\"id\":\"zz:p\",\"initial\":\"a\",\"states\":{"
            + "\"a\":{\"transitions\":[{\"when\":{\"timer\":1},\"to\":\"b\"}]},"
            + "\"b\":{\"on_enter\":[{\"push\":{\"dir\":\"east\",\"limit\":1,\"ticks\":1}}]}}}";
        var rig = new Rig(Machine(Click, Give(Plank, 1)), pusher);
        var from = new WorldPos(3, 10, 4);
        var to = new WorldPos(4, 10, 4);
        rig.Place(new WorldPos(2, 10, 4), rig.Pusher);
        rig.Place(from);
        rig.Active.Add(to);
        rig.Engine.Interact(from, player);
        rig.Engine.Tick();
        Assert.Equal(0, player.Count(Plank));
        rig.Engine.Tick();
        Assert.Equal(1, player.Count(Plank));
    }

    [Fact]
    public void InventoryEffect_GiveOverLimitIsRefused()
    {
        // 上限（EffectLimits.MaxItemCount）を超える付与は丸ごと拒否し、個数は変わらない
        var player = Player();
        player.Add(Plank, int.MaxValue - 1);
        Clicked(Machine(Click, Give(Plank, 9999)), player);
        Assert.Equal(int.MaxValue - 1, player.Count(Plank));
    }
}
