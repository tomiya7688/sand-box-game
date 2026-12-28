using SandBox.Core;
using Xunit;

namespace Core.Tests;

// リスポーン地点を設定する作用 set_respawn（#314）。ブロック ID はこのテスト専用の架空のもの。
// 地点は、ブロックの位置から up マス上（JSON の {"set_respawn":{"up":1〜8}}）。
public class SetRespawnEffectTests
{
    private static readonly WorldPos P = new(4, 10, 4);
    private const string Click = "{\"player_interact\":true}";

    private static string SetRespawn(string body) => "{\"set_respawn\":" + body + "}";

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
    public void SetRespawnEffect_ParsesUpFromJson()
    {
        var def = Parse(Machine(Click, SetRespawn("{\"up\":1}")));

        Assert.Equal(new[] { new SetRespawnEffect(1) }, def.States["done"].OnEnter);
    }

    [Fact]
    public void SetRespawnEffect_OnInteract_WritesPositionUpFromBlock()
    {
        var rig = new Rig(Machine(Click, SetRespawn("{\"up\":1}")));
        rig.Place(P);
        var player = new PlayerState(new WorldPos(0, 0, 0), statDefs: StatTestSupport.Base);

        rig.Engine.Interact(P, player);
        rig.Engine.Tick();

        Assert.Equal(new WorldPos(P.X, P.Y + 1, P.Z), player.RespawnPosition);
    }

    [Fact]
    public void SetRespawnEffect_AfterDeath_RespawnsAtNewPositionWithInitialHealth()
    {
        var rig = new Rig(Machine(Click, SetRespawn("{\"up\":1}")));
        rig.Place(P);
        var player = new PlayerState(new WorldPos(0, 0, 0), statDefs: StatTestSupport.Base);
        rig.Engine.Interact(P, player);
        rig.Engine.Tick();

        player.AddStat("health", -(20));
        Assert.True(player.IsDead);
        for (int i = 0; i < PlayerState.RespawnDelayTicks; i++) player.TickRespawn();

        Assert.False(player.IsDead);
        Assert.Equal(20, player.Stat("health"));
        Assert.Equal(new WorldPos(P.X, P.Y + 1, P.Z), player.Position);
    }

    // 基準のマスが最上段（Y=255）なら、復帰位置は世界の外（Y=256）になる。Y を丸めると基準のマス（固体）の中に復帰するので、変えない
    [Fact]
    public void SetRespawnEffect_AtTopOfWorld_KeepsRespawnPosition()
    {
        var top = new WorldPos(P.X, Chunk.Height - 1, P.Z);
        var rig = new Rig(Machine(Click, SetRespawn("{\"up\":1}")));
        rig.Place(top);
        var player = new PlayerState(new WorldPos(0, 0, 0), statDefs: StatTestSupport.Base);
        var before = player.RespawnPosition;

        rig.Engine.Interact(top, player);
        rig.Engine.Tick();

        Assert.Equal(before, player.RespawnPosition);

        var warnings = new List<string>();
        var plan = new EffectPlanner(rig.World).TryPlan(top, new StateEffect[] { new SetRespawnEffect(1) }, player, warnings);
        Assert.Null(plan);
        Assert.Equal(new[] { EffectPlanner.TopOfWorldRespawnWarning }, warnings);
    }

    [Theory]
    [InlineData("{}")]                      // up が無い
    [InlineData("{\"up\":\"1\"}")]          // 文字列
    [InlineData("{\"up\":0}")]              // 範囲外（下）
    [InlineData("{\"up\":9}")]              // 範囲外（上）
    [InlineData("{\"up\":1,\"x\":2}")]      // 未知のキー
    [InlineData("1")]                       // オブジェクトではない
    public void SetRespawnEffect_BadOrMissingField_IsRejectedAtLoad(string body)
    {
        var def = BehaviorJson.Parse(Machine(Click, SetRespawn(body)), out var error);

        Assert.Null(def);
        Assert.False(string.IsNullOrEmpty(error));
    }
}
