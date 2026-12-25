using SandBox.Core;
using Xunit;

namespace Core.Tests;

public class NeighborConditionTests
{
    private static readonly Color32 Gray = new(128, 128, 128);

    private static BehaviorDefinition Def(string id, string initial, params (string Name, Transition[] Ts, int? Signal)[] states)
    {
        var d = new Dictionary<string, StateDefinition>();
        foreach (var (name, ts, sig) in states) d[name] = new StateDefinition(null, sig, ts);
        return new BehaviorDefinition(id, initial, d);
    }

    // 信号源: 初期状態 on、signal 5、遷移なし
    private static BehaviorDefinition Src() =>
        Def("test:src", "on", ("on", Array.Empty<Transition>(), 5));

    private static BehaviorDefinition Tgt(string id, string initial) =>
        Def(id, initial, ("lit", Array.Empty<Transition>(), null), ("dark", Array.Empty<Transition>(), null));

    private static BehaviorDefinition Sw(Condition when, string id = "test:sw") =>
        Def(id, "a", ("a", new[] { new Transition(when, "b") }, null), ("b", Array.Empty<Transition>(), null));

    private sealed class Rig
    {
        public World World { get; }
        public Chunk Chunk { get; }
        public ActiveBehaviorSet Active { get; } = new();
        public BehaviorEngine Engine { get; }
        private readonly BlockRegistry _registry = new();
        private readonly Dictionary<ushort, BehaviorDefinition> _behaviors = new();

        public Rig(IEnumerable<BehaviorDefinition> defs, bool facing = true)
        {
            World = new World(_registry);
            Chunk = new Chunk(new ChunkPos(0, 0));
            World.AddChunk(Chunk);
            foreach (var def in defs)
            {
                var shape = facing
                    ? new BlockShape("g", true, new Box(new Vec3(0, 0, 0), new Vec3(1, 1, 1)), Array.Empty<ShapeArm>())
                    : null;
                var id = _registry.Register(new BlockDefinition(def.Id + "_block", true, Gray, def.Id, shape));
                _behaviors[id] = def;
            }
            _registry.Register(new BlockDefinition("test:stone", true, Gray));
            Engine = new BehaviorEngine(World, _behaviors, Active, seed: 0);
        }

        public ushort IdOf(string behaviorId) => World.Registry.IdOf(behaviorId + "_block");

        public void Place(WorldPos pos, string behaviorId, Facing facing = Facing.North)
        {
            World.SetBlock(pos, IdOf(behaviorId), facing);
            Active.Add(pos);
        }

        public void PlaceStone(WorldPos pos) => World.SetBlock(pos, World.Registry.IdOf("test:stone"));

        public string StateAt(WorldPos pos)
        {
            // 状態が変わらなかったブロックは保存が無いので、その場合は初期状態
            var s = Chunk.GetBehaviorState(pos.LocalX, pos.Y, pos.LocalZ);
            return s?.CurrentState ?? _behaviors[World.GetBlock(pos)].Initial;
        }
    }

    private static readonly WorldPos P = new(5, 5, 5);

    [Fact]
    public void Not_InvertsSignalAtLeast()
    {
        var defs = new[] { Sw(new NotCondition(new SignalAtLeastCondition(1))), Src() };
        var rig = new Rig(defs);
        rig.Place(P, "test:sw");
        rig.Engine.Tick();
        Assert.Equal("b", rig.StateAt(P));

        var rig2 = new Rig(defs);
        rig2.Place(P, "test:sw");
        rig2.Place(new WorldPos(6, 5, 5), "test:src");
        rig2.Engine.Tick();
        Assert.Equal("a", rig2.StateAt(P));
    }

    [Fact]
    public void Neighbor_BlockOnly()
    {
        var defs = new[] { Sw(new NeighborCondition(NeighborDir.East, "test:src_block", null)), Src() };
        var east = new WorldPos(6, 5, 5);

        var rig = new Rig(defs);
        rig.Place(P, "test:sw");
        rig.Place(east, "test:src");
        rig.Engine.Tick();
        Assert.Equal("b", rig.StateAt(P));

        var rig2 = new Rig(defs);
        rig2.Place(P, "test:sw");
        rig2.PlaceStone(east);
        rig2.Engine.Tick();
        Assert.Equal("a", rig2.StateAt(P));
    }

    [Fact]
    public void Neighbor_StateOnly()
    {
        var defs = new[]
        {
            Sw(new NeighborCondition(NeighborDir.East, null, "lit")),
            Tgt("test:tgt", "lit"), Tgt("test:tgtd", "dark"),
        };
        var east = new WorldPos(6, 5, 5);

        var lit = new Rig(defs); lit.Place(P, "test:sw"); lit.Place(east, "test:tgt"); lit.Engine.Tick();
        Assert.Equal("b", lit.StateAt(P));

        var dark = new Rig(defs); dark.Place(P, "test:sw"); dark.Place(east, "test:tgtd"); dark.Engine.Tick();
        Assert.Equal("a", dark.StateAt(P));

        var stone = new Rig(defs); stone.Place(P, "test:sw"); stone.PlaceStone(east); stone.Engine.Tick();
        Assert.Equal("a", stone.StateAt(P));
    }

    [Fact]
    public void Neighbor_BlockAndState_RequiresBoth()
    {
        var defs = new[]
        {
            Sw(new NeighborCondition(NeighborDir.East, "test:tgt_block", "lit")),
            Tgt("test:tgt", "lit"), Tgt("test:tgtd", "dark"), Src(),
        };
        var east = new WorldPos(6, 5, 5);

        var dark = new Rig(defs); dark.Place(P, "test:sw"); dark.Place(east, "test:tgtd"); dark.Engine.Tick();
        Assert.Equal("a", dark.StateAt(P));

        var src = new Rig(defs); src.Place(P, "test:sw"); src.Place(east, "test:src"); src.Engine.Tick();
        Assert.Equal("a", src.StateAt(P));

        // test:tgtd のブロック名は別なので、同じブロック名で状態だけ違う場合は初期状態 dark の tgt で確かめる
        var lit = new Rig(defs); lit.Place(P, "test:sw"); lit.Place(east, "test:tgt"); lit.Engine.Tick();
        Assert.Equal("b", lit.StateAt(P));
    }

    [Fact]
    public void Neighbor_RelativeDirections_FollowFacing()
    {
        var north = new WorldPos(5, 5, 4);
        var defs = new[]
        {
            Sw(new NeighborCondition(NeighborDir.Left, "test:src_block", null), "test:swl"),
            Sw(new NeighborCondition(NeighborDir.Front, "test:src_block", null), "test:swf"),
            Sw(new NeighborCondition(NeighborDir.Right, "test:src_block", null), "test:swr"),
            Src(),
        };

        // East 向き: left = North
        var rig = new Rig(defs);
        rig.Place(P, "test:swl", Facing.East);
        rig.Place(new WorldPos(10, 5, 5), "test:swf", Facing.East);
        rig.Place(north, "test:src");
        rig.Place(new WorldPos(10, 5, 4), "test:src"); // swf の left 側（front=(11,5,5) には何も無い）
        rig.Engine.Tick();
        Assert.Equal("b", rig.StateAt(P));
        Assert.Equal("a", rig.StateAt(new WorldPos(10, 5, 5)));

        // South 向き: right = West, left = East
        var rig2 = new Rig(defs);
        rig2.Place(P, "test:swr", Facing.South);
        rig2.Place(new WorldPos(4, 5, 5), "test:src");
        rig2.Engine.Tick();
        Assert.Equal("b", rig2.StateAt(P));

        var rig3 = new Rig(defs);
        rig3.Place(P, "test:swl", Facing.South);
        rig3.Place(new WorldPos(6, 5, 5), "test:src");
        rig3.Engine.Tick();
        Assert.Equal("b", rig3.StateAt(P));

        // 入れ替わりの確認: South 向きで left に西の src があっても一致しない
        var rig4 = new Rig(defs);
        rig4.Place(P, "test:swl", Facing.South);
        rig4.Place(new WorldPos(4, 5, 5), "test:src");
        rig4.Engine.Tick();
        Assert.Equal("a", rig4.StateAt(P));

        // 向きなし: front = north
        var rig5 = new Rig(defs, facing: false);
        rig5.Place(P, "test:swf");
        rig5.Place(north, "test:src");
        rig5.Engine.Tick();
        Assert.Equal("b", rig5.StateAt(P));
    }

    [Fact]
    public void Front_ForEastFacing_LooksEast()
    {
        var defs = new[] { Sw(new NeighborCondition(NeighborDir.Front, "test:src_block", null)), Src() };
        var rig = new Rig(defs);
        rig.Place(P, "test:sw", Facing.East);
        rig.Place(new WorldPos(6, 5, 5), "test:src");
        rig.Engine.Tick();
        Assert.Equal("b", rig.StateAt(P));
    }

    [Fact]
    public void Neighbor_UnloadedOrOutOfRange_NeverMatches()
    {
        var east = new Rig(new[] { Sw(new NeighborCondition(NeighborDir.East, "test:src_block", null)), Src() });
        var edge = new WorldPos(15, 5, 5);
        east.Place(edge, "test:sw");
        east.Engine.Tick();
        Assert.Equal("a", east.StateAt(edge));

        var down = new Rig(new[] { Sw(new NeighborCondition(NeighborDir.Down, "test:src_block", null)), Src() });
        var bottom = new WorldPos(5, 0, 5);
        down.Place(bottom, "test:sw");
        down.Engine.Tick();
        Assert.Equal("a", down.StateAt(bottom));

        var up = new Rig(new[] { Sw(new NeighborCondition(NeighborDir.Up, "test:src_block", null)), Src() });
        var top = new WorldPos(5, 255, 5);
        up.Place(top, "test:sw");
        up.Engine.Tick();
        Assert.Equal("a", up.StateAt(top));
    }

    [Fact]
    public void Conditions_SeeStartOfTickWorld()
    {
        var defs = new[]
        {
            Def("test:x", "p", ("p", new[] { new Transition(new NotCondition(new SignalAtLeastCondition(1)), "q") }, null),
                ("q", Array.Empty<Transition>(), null)),
            Def("test:y", "p", ("p", new[] { new Transition(new NeighborCondition(NeighborDir.West, null, "q"), "r") }, null),
                ("q", Array.Empty<Transition>(), null), ("r", Array.Empty<Transition>(), null)),
            Def("test:y2", "p", ("p", new[] { new Transition(new NeighborCondition(NeighborDir.East, null, "q"), "r") }, null),
                ("q", Array.Empty<Transition>(), null), ("r", Array.Empty<Transition>(), null)),
        };
        var places = new (WorldPos Pos, string Id)[]
        {
            (new WorldPos(5, 5, 5), "test:x"),
            (new WorldPos(6, 5, 5), "test:y"),
            (new WorldPos(4, 5, 5), "test:y2"),
        };
        foreach (var order in new[] { new[] { 0, 1, 2 }, new[] { 0, 2, 1 }, new[] { 1, 0, 2 }, new[] { 1, 2, 0 }, new[] { 2, 0, 1 }, new[] { 2, 1, 0 } })
        {
            var rig = new Rig(defs);
            foreach (var i in order) rig.Place(places[i].Pos, places[i].Id);
            rig.Engine.Tick();
            Assert.Equal("q", rig.StateAt(places[0].Pos));
            Assert.Equal("p", rig.StateAt(places[1].Pos));
            Assert.Equal("p", rig.StateAt(places[2].Pos));
            rig.Engine.Tick();
            Assert.Equal("r", rig.StateAt(places[1].Pos));
            Assert.Equal("r", rig.StateAt(places[2].Pos));
        }
    }

    [Fact]
    public void Constructor_RejectsNeighborWithoutBlockAndState()
    {
        var bad = Sw(new NeighborCondition(NeighborDir.Front, null, null));
        var rig = new Rig(Array.Empty<BehaviorDefinition>());
        var map = new Dictionary<ushort, BehaviorDefinition> { [1] = bad };
        Assert.Throws<ArgumentException>(() => new BehaviorEngine(rig.World, map, new ActiveBehaviorSet(), seed: 0));

        var nested = Sw(new NotCondition(new NeighborCondition(NeighborDir.Front, null, null)), "test:n");
        map = new Dictionary<ushort, BehaviorDefinition> { [1] = nested };
        Assert.Throws<ArgumentException>(() => new BehaviorEngine(rig.World, map, new ActiveBehaviorSet(), seed: 0));
    }

    [Fact]
    public void NeverCondition_DoesNotTransition()
    {
        var rig = new Rig(new[] { Sw(new NeverCondition()) });
        rig.Place(P, "test:sw");
        rig.Engine.Tick();
        Assert.Equal("a", rig.StateAt(P));
    }
}
