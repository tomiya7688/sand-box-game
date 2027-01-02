using SandBox.Core;
using Xunit;

namespace Core.Tests;

// 行動エンジンの端の不具合の再現テスト。Issue #222 / #328 / #128 / #162 / #329。
public class BehaviorEngineEdgeRegressionTests
{
    private static readonly Color32 Gray = new(128, 128, 128);

    private sealed class Rig
    {
        public World World { get; }
        public Chunk Chunk { get; }
        public ActiveBehaviorSet Active { get; } = new();
        public BehaviorEngine Engine { get; }
        public Dictionary<ushort, BehaviorDefinition> Behaviors { get; } = new();
        public BlockRegistry Registry { get; } = new();
        public ushort Stone { get; }

        public Rig(params BehaviorDefinition[] defs)
        {
            World = new World(Registry);
            Stone = Registry.Register(new BlockDefinition("test:stone", true, Gray));
            foreach (var def in defs) Define(def);
            Chunk = new Chunk(new ChunkPos(0, 0));
            World.BindBehaviors(Behaviors, Active);
            World.AddChunk(Chunk);
            Engine = new BehaviorEngine(World, Behaviors, Active, seed: 0);
        }

        public ushort Define(BehaviorDefinition def)
        {
            var id = Registry.Register(new BlockDefinition(def.Id + "_block", true, Gray, def.Id));
            Behaviors[id] = def;
            return id;
        }

        public BlockBehaviorState? StateAt(WorldPos p) => Chunk.GetBehaviorState(p.LocalX, p.Y, p.LocalZ);
    }

    private static BehaviorDefinition TwoState(string id, Condition when, params StateEffect[] onEnter) => new(
        id, "a",
        new Dictionary<string, StateDefinition>
        {
            ["a"] = new(null, null, new[] { new Transition(when, "b") }),
            ["b"] = new(null, null, Array.Empty<Transition>()) { OnEnter = onEnter },
        });

    // #222: 自分を動かす作用では、移動先は遷移前の状態のまま（base:gravity が使う）で、空いた位置に状態が残らない
    [Fact]
    public void OnEnterMovingItself_LeavesNoStateBehind_AndDestinationKeepsPreviousState()
    {
        var rig = new Rig(TwoState("test:faller", new TimerCondition(1), new FallEffect(NeighborDir.Down, 2)));
        var from = new WorldPos(4, 10, 4);
        var to = new WorldPos(4, 9, 4);
        rig.World.SetBlock(from, rig.World.Registry.IdOf("test:faller_block"));

        rig.Engine.Tick();

        Assert.Equal(rig.World.Registry.IdOf("test:faller_block"), rig.World.GetBlock(to));
        Assert.Equal("a", rig.StateAt(to)!.Value.CurrentState);
        Assert.Null(rig.StateAt(from));
    }

    // #328: コンストラクタの後に足した定義でも動く
    [Fact]
    public void DefinitionAddedAfterConstruction_Ticks()
    {
        var rig = new Rig();
        var late = TwoState("test:late", new AllCondition(new Condition[] { new TimerCondition(1), new ChanceCondition(1, 1) }));
        var id = rig.Define(late);
        var pos = new WorldPos(4, 10, 4);
        rig.World.SetBlock(pos, id);

        rig.Engine.Tick();

        Assert.Equal("b", rig.StateAt(pos)!.Value.CurrentState);
    }

    // #128 / #165: 押し出しの上限超過は、理由を 1 回だけ警告する
    [Fact]
    public void PushOverLimit_WarnsOnce()
    {
        var rig = new Rig(TwoState("test:piston", new TimerCondition(1), new PushEffect(NeighborDir.Up, 2, null, 2)));
        var pos = new WorldPos(4, 10, 4);
        rig.World.SetBlock(pos, rig.World.Registry.IdOf("test:piston_block"));
        for (int i = 1; i <= 3; i++) rig.World.SetBlock(new WorldPos(4, 10 + i, 4), rig.Stone);

        rig.Engine.Tick();
        var first = rig.Engine.DrainWarnings();
        rig.Engine.Tick();
        var second = rig.Engine.DrainWarnings();

        var warning = Assert.Single(first);
        Assert.Contains("(4, 10, 4)", warning);
        Assert.Contains("2", warning);
        Assert.Empty(second);
        Assert.Equal("a", rig.StateAt(pos)!.Value.CurrentState);
    }

    [Fact]
    public void PushWithinLimit_DoesNotWarn()
    {
        var rig = new Rig(TwoState("test:piston", new TimerCondition(1), new PushEffect(NeighborDir.Up, 2, null, 2)));
        var pos = new WorldPos(4, 10, 4);
        rig.World.SetBlock(pos, rig.World.Registry.IdOf("test:piston_block"));
        rig.World.SetBlock(new WorldPos(4, 11, 4), rig.Stone);

        rig.Engine.Tick();

        Assert.Empty(rig.Engine.DrainWarnings());
    }

    // #128 / #165 項目1: 動かせないブロックに押し出しが当たると、理由を 1 回だけ警告する（黙って飛ばさない）
    [Fact]
    public void PushBlockedByImmovable_WarnsOnce()
    {
        var rig = new Rig(TwoState("test:piston", new TimerCondition(1), new PushEffect(NeighborDir.Up, 2, null, 2)));
        var anvil = rig.Registry.Register(new BlockDefinition("test:anvil", true, Gray, null, null, null, Movable: false));
        var pos = new WorldPos(4, 10, 4);
        rig.World.SetBlock(pos, rig.World.Registry.IdOf("test:piston_block"));
        rig.World.SetBlock(new WorldPos(4, 11, 4), anvil);

        rig.Engine.Tick();
        var first = rig.Engine.DrainWarnings();
        rig.Engine.Tick();
        var second = rig.Engine.DrainWarnings();

        var warning = Assert.Single(first);
        Assert.Contains("(4, 10, 4)", warning);
        Assert.Empty(second);
        Assert.Equal("a", rig.StateAt(pos)!.Value.CurrentState);
    }

    // #165 項目1: 作用を計画できない遷移は飛ばして次の遷移へ入るが、飛ばしたことを警告する
    [Fact]
    public void FailedOnEnter_WarnsAndFallsThroughToNextTransition()
    {
        var def = new BehaviorDefinition(
            "test:fall_through", "a",
            new Dictionary<string, StateDefinition>
            {
                ["a"] = new(null, null, new[]
                {
                    new Transition(new TimerCondition(1), "b"),
                    new Transition(new TimerCondition(1), "c"),
                }),
                ["b"] = new(null, null, Array.Empty<Transition>()) { OnEnter = new StateEffect[] { new PushEffect(NeighborDir.Up, 2, null, 2) } },
                ["c"] = new(null, null, Array.Empty<Transition>()),
            });
        var rig = new Rig(def);
        var anvil = rig.Registry.Register(new BlockDefinition("test:anvil", true, Gray, null, null, null, Movable: false));
        var pos = new WorldPos(4, 10, 4);
        rig.World.SetBlock(pos, rig.World.Registry.IdOf("test:fall_through_block"));
        rig.World.SetBlock(new WorldPos(4, 11, 4), anvil);

        rig.Engine.Tick();

        var warning = Assert.Single(rig.Engine.DrainWarnings());
        Assert.Contains("(4, 10, 4)", warning);
        Assert.Equal("c", rig.StateAt(pos)!.Value.CurrentState);
    }

    // #162: clear に空気を指定しても、空気のマスへは何も書かない
    [Fact]
    public void RetractClearingAir_PlansNoWriteOnAir()
    {
        var rig = new Rig();
        var planner = new EffectPlanner(rig.World);

        var plan = planner.TryPlan(new WorldPos(4, 10, 4),
            new StateEffect[] { new RetractEffect(NeighborDir.Up, rig.Registry.Get(0).Name, 0, 2) });

        Assert.Empty(plan!);
    }

    // #162 項目2: 同じ空きマスを狙う競合は (Y, Z, X) 順の先が勝つ（設計どおり）。置いた順によらず同じ結果で、負けた側は警告する
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void TwoPushersIntoSameCell_LowerPositionWins_RegardlessOfPlacementOrder(bool reversed)
    {
        var rig = new Rig(
            TwoState("test:east", new TimerCondition(1), new PushEffect(NeighborDir.East, 4, "test:head", 2)),
            TwoState("test:west", new TimerCondition(1), new PushEffect(NeighborDir.West, 4, "test:head", 2)));
        var head = rig.Registry.Register(new BlockDefinition("test:head", true, Gray, Movable: false));
        var west = new WorldPos(3, 10, 4);
        var east = new WorldPos(5, 10, 4);
        var placements = new[] { (west, "test:east_block"), (east, "test:west_block") };
        if (reversed) Array.Reverse(placements);
        foreach (var (pos, name) in placements) rig.World.SetBlock(pos, rig.Registry.IdOf(name));

        rig.Engine.Tick();

        Assert.Equal(head, rig.World.GetBlock(new WorldPos(4, 10, 4)));
        Assert.Equal("b", rig.StateAt(west)!.Value.CurrentState);
        Assert.Equal("a", rig.StateAt(east)!.Value.CurrentState);
        Assert.Contains("(5, 10, 4)", Assert.Single(rig.Engine.DrainWarnings()));
    }

    // #329: 状態を消したら保存対象になる。無い状態を消しても変わらない
    [Fact]
    public void ClearBehaviorState_MarksSaveDirty()
    {
        var chunk = new Chunk(new ChunkPos(0, 0));
        chunk.ClearBehaviorState(1, 2, 3);
        Assert.False(chunk.SaveDirty);

        chunk.SetBehaviorState(1, 2, 3, new BlockBehaviorState("a", 0, false, 0));
        chunk.SaveDirty = false;
        chunk.ClearBehaviorState(1, 2, 3);

        Assert.True(chunk.SaveDirty);
    }

    // #141: retract の消すブロックが向きの隣に無いときは、push の上限超過（#128）と同じく理由を 1 回だけ警告する。
    // 遷移は成立させる（警告だけを足し、状態の動きは変えない）。
    [Fact]
    public void RetractWithNoClearTarget_WarnsOnceAndStillTransitions()
    {
        var rig = new Rig(TwoState("test:piston", new TimerCondition(1), new RetractEffect(NeighborDir.Up, "test:stone", 0, 2)));
        var pos = new WorldPos(4, 10, 4);
        rig.World.SetBlock(pos, rig.World.Registry.IdOf("test:piston_block"));

        rig.Engine.Tick();
        var first = rig.Engine.DrainWarnings();
        rig.Engine.Tick();
        var second = rig.Engine.DrainWarnings();

        var warning = Assert.Single(first);
        Assert.Contains("(4, 10, 4)", warning);
        Assert.Contains("test:stone", warning);
        Assert.Empty(second);
        Assert.Equal("b", rig.StateAt(pos)!.Value.CurrentState);
    }

    [Fact]
    public void RetractWithClearTargetPresent_DoesNotWarn()
    {
        var rig = new Rig(TwoState("test:piston", new TimerCondition(1), new RetractEffect(NeighborDir.Up, "test:stone", 0, 2)));
        var pos = new WorldPos(4, 10, 4);
        rig.World.SetBlock(pos, rig.World.Registry.IdOf("test:piston_block"));
        rig.World.SetBlock(new WorldPos(4, 11, 4), rig.Stone);

        rig.Engine.Tick();

        Assert.Empty(rig.Engine.DrainWarnings());
        Assert.Equal(0, rig.World.GetBlock(new WorldPos(4, 11, 4)));
    }
}
