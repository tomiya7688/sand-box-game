using SandBox.Core;
using Xunit;

namespace Core.Tests;

// 条件 player_on（プレイヤーの体がブロックの上に接している）。体の形は画面側が持つので、ここでは探針（StandingProbe）を直接差す。
public class PlayerOnConditionTests
{
    private static readonly Color32 Gray = new(128, 128, 128);
    private static readonly WorldPos P = new(5, 5, 5);

    // up -(player_on)-> down、down -(not player_on)-> up
    private const string PlateJson =
        "{\"id\":\"zz:plate\",\"initial\":\"up\",\"states\":{"
        + "\"up\":{\"transitions\":[{\"when\":{\"player_on\":true},\"to\":\"down\"}]},"
        + "\"down\":{\"transitions\":[{\"when\":{\"not\":{\"player_on\":true}},\"to\":\"up\"}]}}}";

    private sealed class Rig
    {
        public World World { get; }
        public Chunk Chunk { get; }
        public ActiveBehaviorSet Active { get; } = new();
        public BehaviorEngine Engine { get; }
        private readonly BlockRegistry _registry = new();
        private readonly Dictionary<ushort, BehaviorDefinition> _behaviors = new();

        public Rig(string json)
        {
            var def = BehaviorJson.Parse(json, out var error);
            Assert.True(def is not null, error);
            var id = _registry.Register(new BlockDefinition(def!.Id + "_block", true, Gray, def.Id, null));
            _behaviors[id] = def;
            World = new World(_registry);
            Chunk = new Chunk(new ChunkPos(0, 0));
            World.AddChunk(Chunk);
            World.BindBehaviors(_behaviors, Active);
            Engine = new BehaviorEngine(World, _behaviors, Active, seed: 0);
        }

        public void Place(WorldPos pos) => World.SetBlock(pos, _registry.IdOf("zz:plate_block"));

        public string StateAt(WorldPos pos) => Engine.CurrentStateName(pos) ?? "";
    }

    [Fact]
    public void PlayerOn_True_Parses()
    {
        var def = BehaviorJson.Parse(PlateJson, out var error);
        Assert.True(def is not null, error);
        var t = Assert.Single(def!.States["up"].Transitions);
        Assert.IsType<PlayerOnCondition>(t.When);
    }

    [Theory]
    [InlineData("false")]
    [InlineData("1")]
    [InlineData("\"yes\"")]
    public void PlayerOn_NotTrue_IsRejected(string value)
    {
        var json = "{\"id\":\"zz:plate\",\"initial\":\"up\",\"states\":{"
            + "\"up\":{\"transitions\":[{\"when\":{\"player_on\":" + value + "},\"to\":\"up\"}]}}}";
        var def = BehaviorJson.Parse(json, out var error);
        Assert.Null(def);
        Assert.Contains("player_on", error);
    }

    [Fact]
    public void PlayerOn_ProbeSaysStanding_TransitionTaken()
    {
        var rig = new Rig(PlateJson);
        rig.Place(P);
        rig.Engine.StandingProbe = p => p == P;
        rig.Engine.Tick();
        Assert.Equal("down", rig.StateAt(P));
    }

    [Fact]
    public void PlayerOn_ProbeSaysNotStanding_StaysUp()
    {
        var rig = new Rig(PlateJson);
        rig.Place(P);
        rig.Engine.StandingProbe = _ => false;
        rig.Engine.Tick();
        Assert.Equal("up", rig.StateAt(P));
    }

    [Fact]
    public void PlayerOn_NoProbe_IsFalse()
    {
        // 探針が無い（画面が体の位置を渡さない）ときは、プレイヤーがいないのと同じ
        var rig = new Rig(PlateJson);
        rig.Place(P);
        rig.Engine.Tick();
        Assert.Equal("up", rig.StateAt(P));
    }

    [Fact]
    public void PlayerOn_ProbeIsAskedAboutTheBlocksOwnPosition()
    {
        var rig = new Rig(PlateJson);
        rig.Place(P);
        var asked = new List<WorldPos>();
        rig.Engine.StandingProbe = p => { asked.Add(p); return false; };
        rig.Engine.Tick();
        Assert.Contains(P, asked);
        Assert.All(asked, p => Assert.Equal(P, p));
    }

    [Fact]
    public void PlayerOn_LeavingThePlate_ReturnsToUp()
    {
        var rig = new Rig(PlateJson);
        rig.Place(P);
        rig.Engine.StandingProbe = p => p == P;
        rig.Engine.Tick();
        Assert.Equal("down", rig.StateAt(P));

        // 体が離れると、次のティックで元に戻る（乗っている間だけ真）
        rig.Engine.StandingProbe = _ => false;
        rig.Engine.Tick();
        Assert.Equal("up", rig.StateAt(P));
    }
}
