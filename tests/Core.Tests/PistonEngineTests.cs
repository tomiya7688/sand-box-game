using SandBox.Core;
using Xunit;

namespace Core.Tests;

public class PistonEngineTests
{
    private static readonly Color32 Gray = new(128, 128, 128);
    private static readonly Box Unit = new(new Vec3(0, 0, 0), new Vec3(1, 1, 1));

    // ---- 定義 ----

    /// <summary>ピストン。idle -> extending(push) -> extended -> retracting(retract) -> idle。</summary>
    private static BehaviorDefinition Piston(
        string id = "test:piston", NeighborDir dir = NeighborDir.Front, string? fill = "test:head",
        int pull = 0, int limit = 12, int pushTicks = 2, int retractTicks = 2,
        Transition[]? idleExtra = null, string? clear = "test:head")
    {
        var idle = new List<Transition> { new(new SignalAtLeastCondition(1), "extending") };
        if (idleExtra is not null) idle.AddRange(idleExtra);
        return new BehaviorDefinition(id, "idle", new Dictionary<string, StateDefinition>
        {
            ["idle"] = new(null, null, idle),
            ["extending"] = new(null, null, new[] { new Transition(new TimerCondition(2), "extended") })
            {
                OnEnter = new StateEffect[] { new PushEffect(dir, limit, fill, pushTicks) },
            },
            ["extended"] = new(null, null, new[]
            {
                new Transition(new NotCondition(new SignalAtLeastCondition(1)), "retracting"),
            }),
            ["retracting"] = new(null, null, new[] { new Transition(new TimerCondition(2), "idle") })
            {
                OnEnter = new StateEffect[] { new RetractEffect(dir, clear, pull, retractTicks) },
            },
            ["blocked"] = new(null, null, Array.Empty<Transition>()),
        });
    }

    /// <summary>信号源。off から（常に真の遷移で）on になり、on の間 signal 5 を出す。1 ティック目に on になる。</summary>
    private static BehaviorDefinition Src() => new("test:src", "off", new Dictionary<string, StateDefinition>
    {
        ["off"] = new(null, null, new[] { new Transition(new SignalAtLeastCondition(0), "on") }),
        ["on"] = new(null, 5, Array.Empty<Transition>()),
    });

    /// <summary>a から b へ、always（signal_at_least 0）で進むブロック。</summary>
    private static BehaviorDefinition Adv(string id = "test:x") => new(id, "a", new Dictionary<string, StateDefinition>
    {
        ["a"] = new(null, null, new[] { new Transition(new SignalAtLeastCondition(0), "b") }),
        ["b"] = new(null, null, Array.Empty<Transition>()),
    });

    private sealed class Rig
    {
        public World World { get; }
        public Chunk C0 { get; }
        public Chunk C1 { get; }
        public ActiveBehaviorSet Active { get; } = new();
        public BehaviorEngine Engine { get; }
        public ushort Stone { get; }
        public ushort Head { get; }
        public ushort Wall { get; }
        private readonly Dictionary<ushort, BehaviorDefinition> _behaviors = new();

        public Rig(params BehaviorDefinition[] defs)
        {
            var registry = new BlockRegistry();
            Stone = registry.Register(new BlockDefinition("test:stone", true, Gray));
            var shape = new BlockShape("head", true, Unit, Array.Empty<ShapeArm>());
            Head = registry.Register(new BlockDefinition("test:head", true, Gray, Shape: shape, Movable: false));
            Wall = registry.Register(new BlockDefinition("test:wall", true, Gray, Movable: false));
            foreach (var def in defs)
            {
                bool piston = def.Id.StartsWith("test:piston");
                var id = piston
                    ? registry.Register(new BlockDefinition(def.Id + "_block", true, Gray, def.Id, shape, Movable: false))
                    : registry.Register(new BlockDefinition(def.Id + "_block", true, Gray, def.Id));
                _behaviors[id] = def;
            }
            World = new World(registry);
            World.BindBehaviors(_behaviors, Active);
            C0 = new Chunk(new ChunkPos(0, 0));
            C1 = new Chunk(new ChunkPos(1, 0));
            World.AddChunk(C0);
            World.AddChunk(C1);
            Engine = new BehaviorEngine(World, _behaviors, Active, seed: 0);
        }

        public ushort IdOf(string behaviorId) => World.Registry.IdOf(behaviorId + "_block");

        public void Place(WorldPos pos, string behaviorId, Facing facing = Facing.North)
            => World.SetBlock(pos, IdOf(behaviorId), facing);

        public void Run(int ticks) { for (int i = 0; i < ticks; i++) Engine.Tick(); }

        public string? Name(WorldPos pos) => Engine.CurrentStateName(pos);

        public BlockBehaviorState StateAt(WorldPos pos)
        {
            var s = World.GetChunk(pos.Chunk)!.GetBehaviorState(pos.LocalX, pos.Y, pos.LocalZ);
            Assert.NotNull(s);
            return s!.Value;
        }
    }

    // 東向きのピストンと、その前の石、上の信号源。Run(1) で信号源が on、Run(2) でピストンが extending
    private static readonly WorldPos P = new(4, 5, 4);
    private static readonly WorldPos Front1 = new(5, 5, 4);
    private static readonly WorldPos Front2 = new(6, 5, 4);
    private static readonly WorldPos SrcPos = new(4, 6, 4);

    private static Rig EastRig(BehaviorDefinition? piston = null, bool stone = true)
    {
        var rig = new Rig(piston ?? Piston(), Src());
        rig.Place(P, "test:piston", Facing.East);
        if (stone) rig.World.SetBlock(Front1, rig.Stone);
        rig.Place(SrcPos, "test:src");
        return rig;
    }

    // ---- テスト ----

    [Fact]
    public void Push_MovesBlocksAndPlacesHeadInSameTick()
    {
        var rig = EastRig();
        rig.Run(1);
        Assert.Equal("on", rig.Name(SrcPos));
        Assert.Equal("idle", rig.Name(P));
        Assert.Equal(rig.Stone, rig.World.GetBlock(Front1));

        rig.Run(1);
        Assert.Equal("extending", rig.Name(P));
        Assert.Equal(rig.Stone, rig.World.GetBlock(Front2));
        Assert.Equal(rig.Head, rig.World.GetBlock(Front1));
    }

    [Fact]
    public void PushFailure_SkipsTransitionAndEvaluatesNext()
    {
        var def = Piston(idleExtra: new[] { new Transition(new SignalAtLeastCondition(1), "blocked") });
        var rig = EastRig(def, stone: false);
        rig.World.SetBlock(Front1, rig.Wall);
        rig.Run(2);
        Assert.Equal("blocked", rig.Name(P));
        Assert.Equal(rig.Wall, rig.World.GetBlock(Front1));
    }

    [Fact]
    public void PushFailure_LeavesWorldUnchanged()
    {
        var rig = EastRig();
        // 列の先を塞いで失敗させる: 石の先に動かせない壁
        rig.World.SetBlock(Front2, rig.Wall);
        rig.Run(1);

        foreach (var c in new[] { rig.C0, rig.C1 }) c.MeshDirty = false;
        var ids = Enumerable.Range(3, 6).Select(x => rig.World.GetBlock(new WorldPos(x, 5, 4))).ToArray();
        var active = rig.Active.Positions.OrderBy(p => p, WorldPosOrder.Instance).ToArray();

        rig.Run(1);

        Assert.Equal("idle", rig.Name(P));
        Assert.Equal(ids, Enumerable.Range(3, 6).Select(x => rig.World.GetBlock(new WorldPos(x, 5, 4))).ToArray());
        Assert.Equal(rig.Stone, rig.World.GetBlock(Front1));
        Assert.Equal(rig.Wall, rig.World.GetBlock(Front2));
        Assert.Equal(active, rig.Active.Positions.OrderBy(p => p, WorldPosOrder.Instance).ToArray());
        Assert.False(rig.C0.MeshDirty);
        Assert.False(rig.C1.MeshDirty);
        Assert.Empty(rig.Engine.Motions.Records);
    }

    [Fact]
    public void PushFailure_WithoutAlternative_RetriesNextTick()
    {
        var rig = EastRig();
        rig.World.SetBlock(Front2, rig.Wall);
        rig.Run(3);
        Assert.Equal("idle", rig.Name(P));

        rig.World.SetBlock(Front2, 0);
        rig.Run(1);
        Assert.Equal("extending", rig.Name(P));
        Assert.Equal(rig.Stone, rig.World.GetBlock(Front2));
        Assert.Equal(rig.Head, rig.World.GetBlock(Front1));
    }

    [Fact]
    public void Retract_RemovesHead()
    {
        var rig = EastRig();
        rig.Run(2);
        rig.World.SetBlock(SrcPos, 0);
        rig.Run(2);
        Assert.Equal("extended", rig.Name(P));
        Assert.Equal(rig.Head, rig.World.GetBlock(Front1));

        rig.Run(1);
        Assert.Equal("retracting", rig.Name(P));
        Assert.Equal(0, rig.World.GetBlock(Front1));
        Assert.Equal(rig.Stone, rig.World.GetBlock(Front2));
    }

    [Fact]
    public void StickyRetract_PullsBlock()
    {
        var rig = EastRig(Piston(pull: 1));
        rig.Run(2);
        Assert.Equal(rig.Stone, rig.World.GetBlock(Front2));
        rig.World.SetBlock(SrcPos, 0);
        rig.Run(3);
        Assert.Equal("retracting", rig.Name(P));
        Assert.Equal(rig.Stone, rig.World.GetBlock(Front1));
        Assert.Equal(0, rig.World.GetBlock(Front2));
    }

    [Fact]
    public void FullCycle_WithTimers()
    {
        var rig = EastRig();
        var seen = new List<string?>();
        void Step() { rig.Run(1); seen.Add(rig.Name(P)); }

        Step(); Step();                 // 1: idle, 2: extending
        rig.World.SetBlock(SrcPos, 0);
        Step(); Step();                 // 3: extending, 4: extended
        Step();                         // 5: retracting
        Step(); Step();                 // 6: retracting, 7: idle
        Step();                         // 8: idle
        Assert.Equal(new[]
        {
            "idle", "extending", "extending", "extended", "retracting", "retracting", "idle", "idle",
        }, seen.ToArray());
    }

    [Fact]
    public void MovedBlock_DoesNotAdvanceInSameTick()
    {
        // X は同じ Y・Z でピストンより X が大きい = ピストンより後に処理される
        var rig = new Rig(Piston(), Src(), Adv());
        rig.Place(P, "test:piston", Facing.East);
        rig.Place(SrcPos, "test:src");
        rig.Run(1);
        rig.Place(Front1, "test:x");

        rig.Run(1);
        Assert.Equal("extending", rig.Name(P));
        Assert.Equal(rig.Head, rig.World.GetBlock(Front1));
        Assert.Equal("a", rig.Name(Front2));
        Assert.Equal(0, rig.StateAt(Front2).TicksInState);

        rig.Run(1);
        Assert.Equal("b", rig.Name(Front2));
    }

    [Fact]
    public void BlockProcessedBeforeMove_KeepsItsAdvance()
    {
        // ピストンは (4,5,5) で北向き。X は (4,5,4) で Z が小さく、先に処理される
        var rig = new Rig(Piston(), Src(), Adv());
        var piston = new WorldPos(4, 5, 5);
        var x = new WorldPos(4, 5, 4);
        rig.Place(piston, "test:piston", Facing.North);
        rig.Place(new WorldPos(4, 6, 5), "test:src");
        rig.Run(1);
        rig.Place(x, "test:x");

        rig.Run(1);
        Assert.Equal("extending", rig.Name(piston));
        Assert.Equal(rig.Head, rig.World.GetBlock(x));
        Assert.Equal("b", rig.Name(new WorldPos(4, 5, 3)));
    }

    [Fact]
    public void TwoPistons_LowerYWins()
    {
        // 下のピストン (5,4,5) は上へ、横のピストン (5,5,6) は北へ、同じ B (5,5,5) を押す。下は fill 無し
        var rig = new Rig(
            Piston("test:piston_low", NeighborDir.Up, fill: null),
            Piston("test:piston_side"),
            Src());
        var b = new WorldPos(5, 5, 5);
        rig.Place(new WorldPos(5, 4, 5), "test:piston_low");
        rig.Place(new WorldPos(5, 5, 6), "test:piston_side", Facing.North);
        rig.World.SetBlock(b, rig.Stone);
        rig.Place(new WorldPos(5, 4, 6), "test:src");

        rig.Run(2);

        Assert.Equal("extending", rig.Name(new WorldPos(5, 4, 5)));
        Assert.Equal("extending", rig.Name(new WorldPos(5, 5, 6)));
        Assert.Equal(rig.Stone, rig.World.GetBlock(new WorldPos(5, 6, 5)));
        Assert.Equal(0, rig.World.GetBlock(new WorldPos(5, 5, 4)));
        Assert.Equal(rig.Head, rig.World.GetBlock(b));
    }

    [Fact]
    public void TwoPistons_SameYLowerZWins()
    {
        // (5,5,4) は南向き、(4,5,5) は東向き。どちらも B (5,5,5) を押す。Z が小さい前者が勝つ
        var rig = new Rig(Piston("test:piston_a"), Piston("test:piston_b"), Src());
        var b = new WorldPos(5, 5, 5);
        rig.Place(new WorldPos(5, 5, 4), "test:piston_a", Facing.South);
        rig.Place(new WorldPos(4, 5, 5), "test:piston_b", Facing.East);
        rig.World.SetBlock(b, rig.Stone);
        rig.Place(new WorldPos(4, 5, 4), "test:src");

        rig.Run(2);

        Assert.Equal(rig.Stone, rig.World.GetBlock(new WorldPos(5, 5, 6)));
        Assert.Equal(0, rig.World.GetBlock(new WorldPos(6, 5, 5)));
        Assert.Equal("extending", rig.Name(new WorldPos(5, 5, 4)));
    }

    [Fact]
    public void Push_RecordsMotion()
    {
        var rig = EastRig();
        rig.Run(2);
        var rec = Assert.Single(rig.Engine.Motions.Records);
        Assert.Equal(new MotionRecord(Front1, Front2, rig.Stone, rig.Engine.TickCount, 2), rec);
        Assert.Equal(2, rig.Engine.TickCount);
    }

    [Fact]
    public void Motion_ExpiresAndRemeshes()
    {
        var rig = EastRig();
        rig.Run(3);
        Assert.Single(rig.Engine.Motions.Records);

        rig.C0.MeshDirty = false;
        rig.Run(1);
        Assert.Empty(rig.Engine.Motions.Records);
        Assert.True(rig.C0.MeshDirty);
    }

    [Fact]
    public void Fill_WithBehavior_DoesNotAdvanceSameTick()
    {
        var headDef = new BehaviorDefinition("test:headb", "a", new Dictionary<string, StateDefinition>
        {
            ["a"] = new(null, null, new[] { new Transition(new SignalAtLeastCondition(0), "b") }),
            ["b"] = new(null, null, Array.Empty<Transition>()),
        });
        var rig = new Rig(Piston(fill: "test:headb_block"), Src(), headDef);
        rig.Place(P, "test:piston", Facing.East);
        rig.Place(SrcPos, "test:src");

        rig.Run(2);
        Assert.Equal(rig.IdOf("test:headb"), rig.World.GetBlock(Front1));
        Assert.Equal("a", rig.Name(Front1));
        Assert.Equal(0, rig.StateAt(Front1).TicksInState);

        rig.Run(1);
        Assert.Equal("b", rig.Name(Front1));
    }

    [Fact]
    public void Neighbor_SeesStartOfTickWorld()
    {
        // N (6,5,4) は「西の隣が石」で a -> b。石は (4,5,4) にあり、ピストン (3,5,4) が東へ (5,5,4) へ押す
        var n = new BehaviorDefinition("test:n", "a", new Dictionary<string, StateDefinition>
        {
            ["a"] = new(null, null, new[]
            {
                new Transition(new NeighborCondition(NeighborDir.West, "test:stone", null), "b"),
            }),
            ["b"] = new(null, null, Array.Empty<Transition>()),
        });
        var rig = new Rig(Piston(), Src(), n);
        var piston = new WorldPos(3, 5, 4);
        var nPos = new WorldPos(6, 5, 4);
        rig.Place(piston, "test:piston", Facing.East);
        rig.World.SetBlock(new WorldPos(4, 5, 4), rig.Stone);
        rig.Place(new WorldPos(3, 6, 4), "test:src");
        rig.Place(nPos, "test:n");

        rig.Run(2);
        Assert.Equal(rig.Stone, rig.World.GetBlock(new WorldPos(5, 5, 4)));
        Assert.Equal("a", rig.Name(nPos));

        rig.Run(1);
        Assert.Equal("b", rig.Name(nPos));
    }

    [Fact]
    public void PendingInteract_SurvivesMove()
    {
        var x = new BehaviorDefinition("test:x", "a", new Dictionary<string, StateDefinition>
        {
            ["a"] = new(null, null, new[] { new Transition(new PlayerInteractCondition(), "b") }),
            ["b"] = new(null, null, Array.Empty<Transition>()),
        });
        var rig = new Rig(Piston(), Src(), x);
        rig.Place(P, "test:piston", Facing.East);
        rig.Place(SrcPos, "test:src");
        rig.Run(1);
        rig.Place(Front1, "test:x");
        rig.Engine.Interact(Front1);

        rig.Run(1);
        Assert.Equal("a", rig.Name(Front2));
        Assert.True(rig.StateAt(Front2).InteractPending);

        rig.Run(1);
        Assert.Equal("b", rig.Name(Front2));
        Assert.False(rig.StateAt(Front2).InteractPending);
    }

    [Fact]
    public void AcrossChunkBoundary_ContinuesAtNewPosition()
    {
        var timer = new BehaviorDefinition("test:timer", "a", new Dictionary<string, StateDefinition>
        {
            ["a"] = new(null, null, new[] { new Transition(new TimerCondition(3), "b") }),
            ["b"] = new(null, null, Array.Empty<Transition>()),
        });
        var rig = new Rig(Piston(), Src(), timer);
        var piston = new WorldPos(14, 5, 4);
        var from = new WorldPos(15, 5, 4);
        var to = new WorldPos(16, 5, 4);
        rig.Place(piston, "test:piston", Facing.East);
        rig.Place(new WorldPos(14, 6, 4), "test:src");
        rig.Place(from, "test:timer");

        rig.Run(2); // tick 1: timer 1。tick 2: ピストンが押す。timer は後に処理されるので 1 のまま
        Assert.Equal(rig.IdOf("test:timer"), rig.World.GetBlock(to));
        Assert.Equal("a", rig.Name(to));
        Assert.Equal(1, rig.StateAt(to).TicksInState);
        Assert.Contains(to, rig.Active.Positions);
        Assert.DoesNotContain(from, rig.Active.Positions);

        rig.Run(1);
        Assert.Equal(2, rig.StateAt(to).TicksInState);
        rig.Run(1);
        Assert.Equal("b", rig.Name(to));
    }

    [Fact]
    public void Constructor_RejectsOutOfRangeEffects()
    {
        void Build(StateEffect effect)
        {
            var registry = new BlockRegistry();
            registry.Register(new BlockDefinition("test:p_block", true, Gray, "test:p"));
            var def = new BehaviorDefinition("test:p", "idle", new Dictionary<string, StateDefinition>
            {
                ["idle"] = new(null, null, Array.Empty<Transition>()) { OnEnter = new[] { effect } },
            });
            var world = new World(registry);
            _ = new BehaviorEngine(world, new Dictionary<ushort, BehaviorDefinition> { [1] = def }, new ActiveBehaviorSet(), seed: 0);
        }

        Assert.ThrowsAny<ArgumentException>(() => Build(new PushEffect(NeighborDir.Front, 0, null, 2)));
        Assert.ThrowsAny<ArgumentException>(() => Build(new PushEffect(NeighborDir.Front, 13, null, 2)));
        Assert.ThrowsAny<ArgumentException>(() => Build(new PushEffect(NeighborDir.Front, 3, null, 0)));
        Assert.ThrowsAny<ArgumentException>(() => Build(new PushEffect(NeighborDir.Front, 3, null, 21)));
        Assert.ThrowsAny<ArgumentException>(() => Build(new RetractEffect(NeighborDir.Front, null, 2, 2)));
        // 範囲内なら通る
        Build(new PushEffect(NeighborDir.Front, 12, null, 20));
        Build(new RetractEffect(NeighborDir.Front, null, 1, 1));
    }

    [Fact]
    public void Constructor_RangeException_NamesTheField()
    {
        var registry = new BlockRegistry();
        registry.Register(new BlockDefinition("test:p_block", true, Gray, "test:p"));
        var def = new BehaviorDefinition("test:p", "idle", new Dictionary<string, StateDefinition>
        {
            ["idle"] = new(null, null, Array.Empty<Transition>())
            {
                OnEnter = new StateEffect[] { new PushEffect(NeighborDir.Front, 13, null, 2) },
            },
        });
        var world = new World(registry);

        var ex = Assert.Throws<ArgumentOutOfRangeException>(() =>
            new BehaviorEngine(world, new Dictionary<ushort, BehaviorDefinition> { [1] = def }, new ActiveBehaviorSet(), seed: 0));
        Assert.Equal("Limit", ex.ParamName);
    }

    [Fact]
    public void ReadOnlyOrigin_DoesNotMoveNeighbourChunk()
    {
        // 起点（ピストン・信号源）は読み取り専用の C0 にあり、隣の書き込み可能な C1 の石を動かしてはいけない
        var rig = new Rig(Piston(), Src());
        var piston = new WorldPos(15, 5, 4);
        var stone = new WorldPos(16, 5, 4);
        var source = new WorldPos(15, 6, 4);
        rig.Place(piston, "test:piston", Facing.East);
        rig.World.SetBlock(stone, rig.Stone);
        rig.Place(source, "test:src");
        rig.C0.ReadOnly = true;
        rig.C1.SaveDirty = false;

        rig.Run(3);

        Assert.Equal(rig.Stone, rig.World.GetBlock(stone));
        Assert.Equal(PlaceableSlots.AirId, rig.World.GetBlock(new WorldPos(17, 5, 4)));
        Assert.Equal("idle", rig.Name(piston));
        Assert.False(rig.C1.SaveDirty);
    }

    [Fact]
    public void ReadOnlyChunk_InteractAndReplaceDoNothing()
    {
        // 読み取り専用チャンクのブロックは、右クリックにも置換・持ち物の作用にも反応しない
        var y = new BehaviorDefinition("test:y", "a", new Dictionary<string, StateDefinition>
        {
            ["a"] = new(null, null, new[] { new Transition(new PlayerInteractCondition(), "b") }),
            ["b"] = new(null, null, Array.Empty<Transition>())
            {
                OnEnter = new StateEffect[] { new GiveEffect("test:gem", 1), new ReplaceEffect("test:stone") },
            },
        });
        var rig = new Rig(y);
        var pos = new WorldPos(4, 10, 4);
        rig.Place(pos, "test:y");
        rig.C0.ReadOnly = true;
        var player = new PlayerState(new WorldPos(0, 0, 0), statDefs: StatTestSupport.Base);

        rig.Engine.Interact(pos, player);
        rig.Run(1);

        Assert.Equal(rig.IdOf("test:y"), rig.World.GetBlock(pos));
        Assert.Equal("a", rig.Name(pos));
        Assert.Equal(0, player.Count("test:gem"));
        var s = rig.World.GetChunk(pos.Chunk)!.GetBehaviorState(pos.LocalX, pos.Y, pos.LocalZ);
        Assert.True(s is null || !s.Value.InteractPending);
    }
}
