using SandBox.Core;
using Xunit;

namespace Core.Tests;

// #435: 底（y=0）の保護が有効なとき、replace と give を組んだ機械が持ち物を増やし続けないこと。ID はこのテスト専用の架空のもの。
public class ReplaceFloorGiveRegressionTests
{
    private const string TargetId = "zz:target";
    private const string Plank = "zz:plank";
    private const string Click = "{\"player_interact\":true}";

    // idle -(click)-> done(on_enter: replace, give) -(timer 1)-> idle
    private static string MachineJson() =>
        "{\"id\":\"zz:m\",\"initial\":\"idle\",\"states\":{"
        + "\"idle\":{\"transitions\":[{\"when\":" + Click + ",\"to\":\"done\"}]},"
        + "\"done\":{\"on_enter\":[{\"replace\":{\"block\":\"" + TargetId + "\"}},"
        + "{\"give\":{\"item\":\"" + Plank + "\",\"count\":1}}],"
        + "\"transitions\":[{\"when\":{\"timer\":1},\"to\":\"idle\"}]}}}";

    private sealed class Rig
    {
        public World World { get; }
        public ActiveBehaviorSet Active { get; } = new();
        public BehaviorEngine Engine { get; }
        public ushort Machine { get; }
        public ushort Target { get; }

        public Rig()
        {
            var registry = new BlockRegistry();
            World = new World(registry);
            World.AddChunk(new Chunk(new ChunkPos(0, 0)));
            Machine = registry.Register(new BlockDefinition("zz:machine", true, new Color32(1, 2, 3), "zz:m"));
            Target = registry.Register(new BlockDefinition(TargetId, true, new Color32(4, 5, 6)));
            var def = BehaviorJson.Parse(MachineJson(), out var error);
            Assert.True(def is not null, error);
            Engine = new BehaviorEngine(World, new Dictionary<ushort, BehaviorDefinition> { [Machine] = def! }, Active, seed: 0);
        }

    }

    // 1 回のクリック（操作 → 1 Tick）を行う
    private static void Click_(Rig rig, WorldPos pos, PlayerState player)
    {
        rig.Engine.Interact(pos, player);
        rig.Engine.Tick();
    }

    [Fact]
    public void FloorProtected_ReplaceAndGive_DoNotGiveOrReplace()
    {
        var rig = new Rig();
        rig.World.ProtectFloor = true;
        var pos = new WorldPos(4, 0, 4);
        rig.World.SetBlock(pos, rig.Machine);
        rig.Active.Add(pos);
        var player = new PlayerState(new WorldPos(0, 0, 0), statDefs: StatTestSupport.Base);

        Click_(rig, pos, player);

        // 底の機械は置換できないので、作用は全体が失敗し、状態も持ち物も変わらない
        Assert.Equal(rig.Machine, rig.World.GetBlock(pos));
        Assert.Equal("idle", rig.Engine.CurrentStateName(pos));
        Assert.Equal(0, player.Count(Plank));
    }

    [Fact]
    public void FloorProtected_RepeatedClicks_DoNotGrowItems()
    {
        var rig = new Rig();
        rig.World.ProtectFloor = true;
        var pos = new WorldPos(4, 0, 4);
        rig.World.SetBlock(pos, rig.Machine);
        rig.Active.Add(pos);
        var player = new PlayerState(new WorldPos(0, 0, 0), statDefs: StatTestSupport.Base);

        for (int i = 0; i < 20; i++) Click_(rig, pos, player);

        Assert.Equal(0, player.Count(Plank));
        Assert.Equal(rig.Machine, rig.World.GetBlock(pos));
    }

    [Fact]
    public void FloorUnprotected_ReplaceAndGive_WorkAsBefore()
    {
        // 対照: 底の保護が無ければ、置換と収穫は通常どおり 1 回ずつ行われる
        var rig = new Rig();
        var pos = new WorldPos(4, 10, 4);
        rig.World.SetBlock(pos, rig.Machine);
        rig.Active.Add(pos);
        var player = new PlayerState(new WorldPos(0, 0, 0), statDefs: StatTestSupport.Base);

        Click_(rig, pos, player);

        Assert.Equal(rig.Target, rig.World.GetBlock(pos));
        // 置換で機械が消えるので、動きの状態は残らない
        Assert.Null(rig.Engine.CurrentStateName(pos));
        Assert.Equal(1, player.Count(Plank));
    }
}
