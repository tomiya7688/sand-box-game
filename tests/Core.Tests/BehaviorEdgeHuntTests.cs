using SandBox.Core;
using Xunit;

namespace Core.Tests;

// 振る舞いの境界の入力を確かめる（バグ探し）。既存のテストが触れていない入力だけを置く。
// 失敗するテストは「期待（仕様・JSON の説明）と実際の差」を示す候補。ここでは直さない。
public class BehaviorEdgeHuntTests
{
    private static readonly Color32 Gray = new(128, 128, 128);
    private static readonly WorldPos Origin = new(0, 10, 0);

    private sealed class Rig
    {
        public World World { get; }
        public BlockRegistry Registry { get; } = new();
        public ActiveBehaviorSet Active { get; } = new();
        public BehaviorEngine Engine { get; }
        private readonly Dictionary<ushort, BehaviorDefinition> _behaviors = new();

        public Rig(bool loadChunk1 = true, params BehaviorDefinition[] defs)
        {
            Registry.Register(new BlockDefinition("test:stone", true, Gray));
            Registry.Register(new BlockDefinition("test:fill", true, Gray));
            Registry.Register(new BlockDefinition("test:wall", true, Gray, Movable: false));
            foreach (var def in defs)
            {
                var id = Registry.Register(new BlockDefinition(def.Id + "_block", true, Gray, def.Id));
                _behaviors[id] = def;
            }
            World = new World(Registry);
            World.AddChunk(new Chunk(new ChunkPos(0, 0)));
            if (loadChunk1) World.AddChunk(new Chunk(new ChunkPos(1, 0)));
            World.BindBehaviors(_behaviors, Active);
            Engine = new BehaviorEngine(World, _behaviors, Active, seed: 0);
        }

        public void Put(WorldPos p, string blockName) => World.SetBlock(p, Registry.IdOf(blockName));

        public void Put(WorldPos p, BehaviorDefinition def)
        {
            World.SetBlock(p, Registry.IdOf(def.Id + "_block"));
            Active.Add(p);
        }

        public ushort IdOfBehavior(BehaviorDefinition def) => Registry.IdOf(def.Id + "_block");
        public ushort At(WorldPos p) => World.GetBlock(p);
        public string? State(WorldPos p) => Engine.CurrentStateName(p);
        public void Tick(int n = 1) { for (int i = 0; i < n; i++) Engine.Tick(); }
    }

    private static Transition On(string to) => new(new PlayerInteractCondition(), to);

    // 右クリックで push 状態へ入り、1 ティック後に idle へ戻る作用ブロック。
    private static BehaviorDefinition Actor(string id, params StateEffect[] effects) => new(
        id, "idle",
        new Dictionary<string, StateDefinition>
        {
            ["idle"] = new(null, null, new[] { On("push") }),
            ["push"] = new(null, null, new[] { new Transition(new TimerCondition(1), "idle") }) { OnEnter = effects },
        });

    // 作用だけを持つ定義を、ワールドを持たずに組み立てる（エンジンの検証だけを見るため）。
    private static void BuildEngine(BehaviorDefinition def)
    {
        var reg = new BlockRegistry();
        var id = reg.Register(new BlockDefinition(def.Id + "_block", true, Gray, def.Id));
        _ = new BehaviorEngine(new World(reg), new Dictionary<ushort, BehaviorDefinition> { [id] = def },
            new ActiveBehaviorSet(), seed: 0);
    }

    private static string Wrap(string when) =>
        "{\"id\":\"t:x\",\"initial\":\"a\",\"states\":{\"a\":{\"transitions\":[{\"to\":\"a\",\"when\":" + when + "}]}}}";

    // ---- timer ----

    [Fact]
    public void Timer72000_FiresOnExactly72000thTick()
    {
        var def = new BehaviorDefinition("test:slow", "a", new Dictionary<string, StateDefinition>
        {
            ["a"] = new(null, null, new[] { new Transition(new TimerCondition(72000), "b") }),
            ["b"] = new(null, null, Array.Empty<Transition>()),
        });
        var rig = new Rig(true, def);
        rig.Put(new WorldPos(4, 10, 4), def);
        var pos = new WorldPos(4, 10, 4);

        rig.Tick(71999);
        Assert.Equal("a", rig.State(pos));
        rig.Tick();
        Assert.Equal("b", rig.State(pos));
    }

    [Fact]
    public void Timer72000_JsonAccepted_72001Rejected()
    {
        var ok = BehaviorJson.Parse(Wrap("{\"timer\":72000}"), out var e1);
        Assert.NotNull(ok);
        Assert.Equal("", e1);

        var ng = BehaviorJson.Parse(Wrap("{\"timer\":72001}"), out var e2);
        Assert.Null(ng);
        Assert.Contains("72000", e2);
    }

    [Fact]
    public void EngineConstructor_RejectsTimerZero()
    {
        var def = new BehaviorDefinition("test:t0", "a", new Dictionary<string, StateDefinition>
        {
            ["a"] = new(null, null, new[] { new Transition(new TimerCondition(0), "a") }),
        });
        Assert.ThrowsAny<ArgumentException>(() => BuildEngine(def));
    }

    [Fact]
    public void EngineConstructor_RejectsTimerAbove72000()
    {
        var def = new BehaviorDefinition("test:t72001", "a", new Dictionary<string, StateDefinition>
        {
            ["a"] = new(null, null, new[] { new Transition(new TimerCondition(72001), "a") }),
        });
        Assert.ThrowsAny<ArgumentException>(() => BuildEngine(def));
    }

    // ---- push の上限 ----

    [Fact]
    public void Push_Limit12_MovesTwelveBlocksInOneTick()
    {
        var piston = Actor("test:push12", new PushEffect(NeighborDir.East, 12, null, 1));
        var rig = new Rig(true, piston);
        rig.Put(Origin, piston);
        for (int x = 1; x <= 12; x++) rig.Put(new WorldPos(x, 10, 0), "test:stone");

        rig.Engine.Interact(Origin);
        rig.Tick();

        Assert.Equal("push", rig.State(Origin));
        Assert.Equal(0, rig.At(new WorldPos(1, 10, 0)));
        for (int x = 2; x <= 13; x++)
            Assert.Equal(rig.Registry.IdOf("test:stone"), rig.At(new WorldPos(x, 10, 0)));
    }

    [Fact]
    public void Push_Limit12_With13Blocks_IsRefusedAndNothingMoves()
    {
        var piston = Actor("test:push12b", new PushEffect(NeighborDir.East, 12, null, 1));
        var rig = new Rig(true, piston);
        rig.Put(Origin, piston);
        for (int x = 1; x <= 13; x++) rig.Put(new WorldPos(x, 10, 0), "test:stone");

        rig.Engine.Interact(Origin);
        rig.Tick();

        Assert.Equal("idle", rig.State(Origin));
        for (int x = 1; x <= 13; x++)
            Assert.Equal(rig.Registry.IdOf("test:stone"), rig.At(new WorldPos(x, 10, 0)));
    }

    // ---- chance ----

    private static string ChanceJson(int num, int den) =>
        Wrap("{\"chance\":{\"num\":" + num + ",\"den\":" + den + "}}");

    [Fact]
    public void Chance_DenZero_JsonRejected()
    {
        var def = BehaviorJson.Parse(ChanceJson(0, 0), out var error);
        Assert.Null(def);
        Assert.Contains("den", error);
    }

    [Fact]
    public void Chance_NumGreaterThanDen_JsonRejected()
    {
        var def = BehaviorJson.Parse(ChanceJson(3, 2), out var error);
        Assert.Null(def);
        Assert.Contains("num", error);
    }

    [Fact]
    public void Chance_NegativeNum_JsonRejected()
    {
        var def = BehaviorJson.Parse(ChanceJson(-1, 2), out _);
        Assert.Null(def);
    }

    [Fact]
    public void Chance_NumEqualsDen_JsonAccepted()
    {
        var def = BehaviorJson.Parse(ChanceJson(2, 2), out var error);
        Assert.NotNull(def);
        Assert.Equal("", error);
    }

    [Fact]
    public void Chance_DirectDenZero_EngineRejects()
    {
        var def = new BehaviorDefinition("test:cz", "a", new Dictionary<string, StateDefinition>
        {
            ["a"] = new(null, null, new[] { new Transition(new ChanceCondition(0, 0), "a") }),
        });
        Assert.ThrowsAny<ArgumentException>(() => BuildEngine(def));
    }

    [Fact]
    public void Chance_DirectNumGreaterThanDen_EngineRejects()
    {
        var def = new BehaviorDefinition("test:cn", "a", new Dictionary<string, StateDefinition>
        {
            ["a"] = new(null, null, new[] { new Transition(new ChanceCondition(3, 2), "a") }),
        });
        Assert.ThrowsAny<ArgumentException>(() => BuildEngine(def));
    }

    [Fact]
    public void Chance_NumEqualsDen_AlwaysFires_NumZero_NeverFires()
    {
        var always = new BehaviorDefinition("test:always", "a", new Dictionary<string, StateDefinition>
        {
            ["a"] = new(null, null, new[] { new Transition(new ChanceCondition(2, 2), "b") }),
            ["b"] = new(null, null, Array.Empty<Transition>()),
        });
        var never = new BehaviorDefinition("test:never", "a", new Dictionary<string, StateDefinition>
        {
            ["a"] = new(null, null, new[] { new Transition(new ChanceCondition(0, 2), "b") }),
            ["b"] = new(null, null, Array.Empty<Transition>()),
        });
        var rig = new Rig(true, always, never);
        var pAlways = new WorldPos(4, 10, 4);
        var pNever = new WorldPos(6, 10, 4);
        rig.Put(pAlways, always);
        rig.Put(pNever, never);

        rig.Tick();
        Assert.Equal("b", rig.State(pAlways));
        rig.Tick(200);
        Assert.Equal("a", rig.State(pNever));
    }

    // ---- 空の振る舞い・空の状態 ----

    [Fact]
    public void EmptyStates_JsonRejected()
    {
        var def = BehaviorJson.Parse("{\"id\":\"t:x\",\"initial\":\"a\",\"states\":{}}", out var error);
        Assert.Null(def);
        Assert.Contains("states", error);
    }

    [Fact]
    public void EmptyStates_DirectEngineRejects()
    {
        var def = new BehaviorDefinition("test:empty", "a", new Dictionary<string, StateDefinition>());
        Assert.ThrowsAny<ArgumentException>(() => BuildEngine(def));
    }

    [Fact]
    public void StateWithoutTransitions_StaysPutForever()
    {
        var def = new BehaviorDefinition("test:dead", "a", new Dictionary<string, StateDefinition>
        {
            ["a"] = new(null, null, Array.Empty<Transition>()),
        });
        var rig = new Rig(true, def);
        var pos = new WorldPos(4, 10, 4);
        rig.Put(pos, def);

        rig.Tick(100);
        Assert.Equal("a", rig.State(pos));
    }

    // ---- 同じマスに作用が 2 つ ----

    [Fact]
    public void TwoEffectsOnSameCell_PushFillThenRetractClear_LeavesCellAir()
    {
        var piston = Actor("test:fill_then_clear",
            new PushEffect(NeighborDir.East, 1, "test:fill", 1),
            new RetractEffect(NeighborDir.East, "test:fill", 0, 1));
        var rig = new Rig(true, piston);
        rig.Put(Origin, piston);

        rig.Engine.Interact(Origin);
        rig.Tick();

        Assert.Equal("push", rig.State(Origin));
        Assert.Equal(0, rig.At(new WorldPos(1, 10, 0)));
    }

    // ---- 隣の条件と世界の端 ----

    [Fact]
    public void Neighbor_AtTopEdge_MissingNeighbourIsNotMatched()
    {
        var edge = new BehaviorDefinition("test:edge_up", "a", new Dictionary<string, StateDefinition>
        {
            ["a"] = new(null, null, new[] { new Transition(new NeighborCondition(NeighborDir.Up, null, "x"), "b") }),
            ["b"] = new(null, null, Array.Empty<Transition>()),
        });
        var rig = new Rig(true, edge);
        var top = new WorldPos(4, 255, 4);
        rig.Put(top, edge);

        rig.Tick(3);
        Assert.Equal("a", rig.State(top));
    }

    [Fact]
    public void NotNeighbor_AtBottomEdge_MissingNeighbourCountsAsNoMatch()
    {
        var edge = new BehaviorDefinition("test:edge_not", "a", new Dictionary<string, StateDefinition>
        {
            ["a"] = new(null, null, new[]
            {
                new Transition(new NotCondition(new NeighborCondition(NeighborDir.Down, null, "x")), "b"),
            }),
            ["b"] = new(null, null, Array.Empty<Transition>()),
        });
        var rig = new Rig(true, edge);
        var bottom = new WorldPos(8, 0, 4);
        rig.Put(bottom, edge);

        rig.Tick();
        Assert.Equal("b", rig.State(bottom));
    }

    [Fact]
    public void Neighbor_AcrossChunkBorder_UnloadedNeighbourDoesNotMatch_LoadedOneDoes()
    {
        var border = new BehaviorDefinition("test:border", "a", new Dictionary<string, StateDefinition>
        {
            ["a"] = new(null, null, new[] { new Transition(new NeighborCondition(NeighborDir.East, "test:stone", null), "b") }),
            ["b"] = new(null, null, Array.Empty<Transition>()),
        });
        var rig = new Rig(false, border);
        var pos = new WorldPos(15, 10, 0);
        rig.Put(pos, border);

        rig.Tick(2);
        Assert.Equal("a", rig.State(pos));

        rig.World.AddChunk(new Chunk(new ChunkPos(1, 0)));
        rig.World.SetBlock(new WorldPos(16, 10, 0), rig.Registry.IdOf("test:stone"));
        rig.Tick();
        Assert.Equal("b", rig.State(pos));
    }

    [Fact]
    public void Neighbor_WithBlockAndState_RequiresBoth()
    {
        var both = new BehaviorDefinition("test:both", "a", new Dictionary<string, StateDefinition>
        {
            ["a"] = new(null, null, new[]
            {
                new Transition(new NeighborCondition(NeighborDir.East, "test:stone", "x"), "b"),
            }),
            ["b"] = new(null, null, Array.Empty<Transition>()),
        });
        var rig = new Rig(true, both);
        var pos = new WorldPos(4, 10, 4);
        rig.Put(pos, both);
        rig.Put(new WorldPos(5, 10, 4), "test:stone"); // 石は動きを持たないので state は null

        rig.Tick(2);
        Assert.Equal("a", rig.State(pos));
    }

    // ---- 押し出しと世界の端・読込境界 ----

    [Fact]
    public void Push_AcrossChunkBorder_MovesIntoNextChunk()
    {
        var piston = Actor("test:cross", new PushEffect(NeighborDir.East, 1, null, 1));
        var rig = new Rig(true, piston);
        var pos = new WorldPos(15, 10, 0);
        rig.Put(pos, piston);
        rig.Put(new WorldPos(16, 10, 0), "test:stone");

        rig.Engine.Interact(pos);
        rig.Tick();

        Assert.Equal(0, rig.At(new WorldPos(16, 10, 0)));
        Assert.Equal(rig.Registry.IdOf("test:stone"), rig.At(new WorldPos(17, 10, 0)));
    }

    [Fact]
    public void Push_IntoUnloadedChunk_IsRefused()
    {
        var piston = Actor("test:unloaded", new PushEffect(NeighborDir.East, 1, null, 1));
        var rig = new Rig(false, piston);
        var pos = new WorldPos(15, 10, 0);
        rig.Put(pos, piston);

        rig.Engine.Interact(pos);
        rig.Tick();

        Assert.Equal("idle", rig.State(pos));
    }

    [Fact]
    public void Push_DownFromBottomRow_IsRefused()
    {
        var piston = Actor("test:bottom", new PushEffect(NeighborDir.Down, 1, null, 1));
        var rig = new Rig(true, piston);
        var pos = new WorldPos(4, 0, 4);
        rig.Put(pos, piston);

        rig.Engine.Interact(pos);
        rig.Tick();

        Assert.Equal("idle", rig.State(pos));
    }

    [Fact]
    public void Push_OntoProtectedFloor_IsRefused()
    {
        var piston = Actor("test:floor", new PushEffect(NeighborDir.Down, 1, null, 1));
        var rig = new Rig(true, piston);
        rig.World.ProtectFloor = true;
        var pos = new WorldPos(4, 1, 4);
        rig.Put(pos, piston);
        var floor = new WorldPos(4, 0, 4);
        rig.Put(floor, "test:stone");

        rig.Engine.Interact(pos);
        rig.Tick();

        Assert.Equal("idle", rig.State(pos));
        Assert.Equal(rig.Registry.IdOf("test:stone"), rig.At(floor));
    }

    [Fact]
    public void PushedBehaviourBlock_KeepsItsStateMachineAtNewCell()
    {
        var mover = new BehaviorDefinition("test:mover", "a", new Dictionary<string, StateDefinition>
        {
            ["a"] = new(null, null, new[] { new Transition(new TimerCondition(3), "b") }),
            ["b"] = new(null, null, Array.Empty<Transition>()),
        });
        var piston = Actor("test:shove", new PushEffect(NeighborDir.East, 1, null, 1));
        var rig = new Rig(true, piston, mover);
        rig.Put(Origin, piston);
        var from = new WorldPos(1, 10, 0);
        var to = new WorldPos(2, 10, 0);
        rig.Put(from, mover);

        rig.Engine.Interact(Origin);
        rig.Tick();
        Assert.Equal(rig.IdOfBehavior(mover), rig.At(to));
        Assert.Equal("a", rig.State(to));

        rig.Tick(3);
        Assert.Equal("b", rig.State(to));
    }

    [Fact]
    public void TwoPistonsFacingEachOther_DoNotMoveTheSameBlockTwiceInOneTick()
    {
        var pushE = Actor("test:push_e", new PushEffect(NeighborDir.East, 1, null, 1));
        var pushW = Actor("test:push_w", new PushEffect(NeighborDir.West, 1, null, 1));
        var rig = new Rig(true, pushE, pushW);
        var eastPiston = new WorldPos(0, 10, 0);
        var westPiston = new WorldPos(3, 10, 0);
        rig.Put(eastPiston, pushE);
        rig.Put(westPiston, pushW);
        rig.Put(new WorldPos(1, 10, 0), "test:stone");

        rig.Engine.Interact(eastPiston);
        rig.Engine.Interact(westPiston);
        rig.Tick();

        // 東の押し出しで石は 2 へ動く。西の押し出しは同じ石を 1 回だけ動かすはずなので、石は 2 に残る。
        Assert.Equal(0, rig.At(new WorldPos(1, 10, 0)));
        Assert.Equal(rig.Registry.IdOf("test:stone"), rig.At(new WorldPos(2, 10, 0)));
    }

    // ---- 持ち物 ----

    [Fact]
    public void Take_WhenShort_SkipsTransitionAndKeepsItems()
    {
        var shop = Shop();
        var rig = new Rig(true, shop);
        rig.Put(Origin, shop);
        var actor = new PlayerState(new WorldPos(0, 0, 0), new Dictionary<string, int> { ["test:coin"] = 2 });

        rig.Engine.Interact(Origin, actor);
        rig.Tick();

        Assert.Equal("idle", rig.State(Origin));
        Assert.Equal(2, actor.Count("test:coin"));
    }

    [Fact]
    public void Take_WhenExact_TakesAllAndEntersState()
    {
        var shop = Shop();
        var rig = new Rig(true, shop);
        rig.Put(Origin, shop);
        var actor = new PlayerState(new WorldPos(0, 0, 0), new Dictionary<string, int> { ["test:coin"] = 3 });

        rig.Engine.Interact(Origin, actor);
        rig.Tick();

        Assert.Equal("sold", rig.State(Origin));
        Assert.Equal(0, actor.Count("test:coin"));
    }

    [Fact]
    public void InventoryTransition_WithoutActor_IsSkipped()
    {
        var shop = Shop();
        var rig = new Rig(true, shop);
        rig.Put(Origin, shop);

        rig.Engine.Interact(Origin);
        rig.Tick();

        Assert.Equal("idle", rig.State(Origin));
    }

    private static BehaviorDefinition Shop() => new(
        "test:shop", "idle",
        new Dictionary<string, StateDefinition>
        {
            ["idle"] = new(null, null, new[] { On("sold") }),
            ["sold"] = new(null, null, Array.Empty<Transition>())
            {
                OnEnter = new StateEffect[] { new TakeEffect("test:coin", 3) },
            },
        });

    // ---- 遷移の飛ばし方 ----

    [Fact]
    public void FailedOnEnter_FallsThroughToNextTransition()
    {
        var fall = new BehaviorDefinition("test:fall", "idle", new Dictionary<string, StateDefinition>
        {
            ["idle"] = new(null, null, new[] { On("push"), On("other") }),
            ["push"] = new(null, null, Array.Empty<Transition>())
            {
                OnEnter = new StateEffect[] { new PushEffect(NeighborDir.East, 1, null, 1) },
            },
            ["other"] = new(null, null, Array.Empty<Transition>()),
        });
        var rig = new Rig(true, fall);
        rig.Put(Origin, fall);
        rig.Put(new WorldPos(1, 10, 0), "test:wall");

        rig.Engine.Interact(Origin);
        rig.Tick();

        Assert.Equal("other", rig.State(Origin));
    }

    [Fact]
    public void Replace_ToAnotherBehaviour_StartsAtItsInitialState()
    {
        var post = new BehaviorDefinition("test:post", "a", new Dictionary<string, StateDefinition>
        {
            ["a"] = new(null, null, new[] { new Transition(new TimerCondition(5), "b") }),
            ["b"] = new(null, null, Array.Empty<Transition>()),
        });
        var swapper = new BehaviorDefinition("test:swapper", "idle", new Dictionary<string, StateDefinition>
        {
            ["idle"] = new(null, null, new[] { On("swap") }),
            ["swap"] = new(null, null, Array.Empty<Transition>())
            {
                OnEnter = new StateEffect[] { new ReplaceEffect("test:post_block") },
            },
        });
        var rig = new Rig(true, swapper, post);
        rig.Put(Origin, swapper);

        rig.Engine.Interact(Origin);
        rig.Tick();
        Assert.Equal(rig.IdOfBehavior(post), rig.At(Origin));
        Assert.Equal("a", rig.State(Origin));

        for (int i = 0; i < 10 && rig.State(Origin) != "b"; i++) rig.Tick();
        Assert.Equal("b", rig.State(Origin));
    }

    [Fact]
    public void StaleActivePosition_IsRemovedOnTick()
    {
        var rig = new Rig(true);
        rig.Active.Add(new WorldPos(4, 10, 4));

        rig.Tick();

        Assert.False(rig.Active.Contains(new WorldPos(4, 10, 4)));
    }

    // ---- 直接組み立てた定義の検証（読込時と同じ範囲か） ----

    [Fact]
    public void EngineConstructor_RejectsEmptyAllCondition_AsLoaderDoes()
    {
        var def = new BehaviorDefinition("test:all0", "a", new Dictionary<string, StateDefinition>
        {
            ["a"] = new(null, null, new[] { new Transition(new AllCondition(Array.Empty<Condition>()), "a") }),
        });
        Assert.ThrowsAny<ArgumentException>(() => BuildEngine(def));
    }

    [Fact]
    public void EngineConstructor_RejectsEmptyAnyCondition_AsLoaderDoes()
    {
        var def = new BehaviorDefinition("test:any0", "a", new Dictionary<string, StateDefinition>
        {
            ["a"] = new(null, null, new[] { new Transition(new AnyCondition(Array.Empty<Condition>()), "a") }),
        });
        Assert.ThrowsAny<ArgumentException>(() => BuildEngine(def));
    }
}
