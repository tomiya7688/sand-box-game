using SandBox.Core;
using Xunit;

namespace Core.Tests;

public class WorldFloorTests
{
    private static readonly Color32 Gray = new(128, 128, 128);
    private static readonly Box Unit = new(new Vec3(0, 0, 0), new Vec3(1, 1, 1));

    private sealed class Setup
    {
        public World World { get; }
        public ushort Stone { get; }
        public ushort Dirt { get; }
        public ushort Head { get; }

        public Setup()
        {
            var registry = new BlockRegistry();
            Stone = registry.Register(new BlockDefinition("test:stone", true, Gray));
            Dirt = registry.Register(new BlockDefinition("test:dirt", true, Gray));
            Head = registry.Register(new BlockDefinition("test:head", true, Gray, Movable: false));
            World = new World(registry);
            World.AddChunk(new Chunk(new ChunkPos(0, 0)));
        }

        /// <summary>1 単位として SetBlock を実行し、記録の結果を返す。</summary>
        public UndoEndResult RecordUnit(Action body)
        {
            var journal = new UndoJournal();
            World.Journal = journal;
            journal.BeginUnit("test");
            body();
            var result = journal.EndUnit();
            World.Journal = null;
            return result;
        }
    }

    // ---- SetBlock ----

    [Fact]
    public void SetBlock_LockedFloor_IsIgnored()
    {
        var s = new Setup();
        var p0 = new WorldPos(0, 0, 0);
        s.World.SetBlock(p0, s.Stone);
        s.World.ProtectFloor = true;

        var result = s.RecordUnit(() =>
        {
            s.World.SetBlock(p0, 0);
            s.World.SetBlock(p0, s.Dirt);
        });

        Assert.Equal(s.Stone, s.World.GetBlock(p0));
        Assert.Equal(UndoEndResult.Empty, result);
    }

    [Fact]
    public void SetBlock_AirAtY0_CanBeFilledThenLocked()
    {
        var s = new Setup();
        var p0 = new WorldPos(3, 0, 3);
        s.World.ProtectFloor = true;

        s.World.SetBlock(p0, s.Stone);
        Assert.Equal(s.Stone, s.World.GetBlock(p0));

        s.World.SetBlock(p0, 0);
        Assert.Equal(s.Stone, s.World.GetBlock(p0));
    }

    [Fact]
    public void SetBlock_Y1_IsNotProtected()
    {
        var s = new Setup();
        var p1 = new WorldPos(0, 1, 0);
        s.World.SetBlock(p1, s.Stone);
        s.World.ProtectFloor = true;

        s.World.SetBlock(p1, 0);

        Assert.Equal(0, s.World.GetBlock(p1));
    }

    [Fact]
    public void SetBlock_ProtectFloorOff_BreaksY0()
    {
        var s = new Setup();
        var p0 = new WorldPos(0, 0, 0);
        s.World.SetBlock(p0, s.Stone);

        Assert.False(s.World.ProtectFloor);
        s.World.SetBlock(p0, 0);

        Assert.Equal(0, s.World.GetBlock(p0));
    }

    [Fact]
    public void SetBlock_NegativeCoordsAndChunkEdge_AreLocked()
    {
        var reg = new BlockRegistry();
        var stone = reg.Register(new BlockDefinition("test:stone", true, Gray));
        var world = new World(reg);
        world.AddChunk(new Chunk(new ChunkPos(-1, -1)));
        world.AddChunk(new Chunk(new ChunkPos(0, 0)));
        world.AddChunk(new Chunk(new ChunkPos(0, 1)));

        var neg = new WorldPos(-1, 0, -1);
        var edge = new WorldPos(15, 0, 16);
        world.SetBlock(neg, stone);
        world.SetBlock(edge, stone);
        world.ProtectFloor = true;

        world.SetBlock(neg, 0);
        world.SetBlock(edge, 0);

        Assert.Equal(stone, world.GetBlock(neg));
        Assert.Equal(stone, world.GetBlock(edge));
    }

    [Fact]
    public void Undo_BlockPlacedAtY0_RemovesIt()
    {
        var s = new Setup();
        var journal = new UndoJournal();
        s.World.Journal = journal;
        s.World.ProtectFloor = true;
        var p0 = new WorldPos(2, 0, 2);

        journal.BeginUnit("設置");
        s.World.SetBlock(p0, s.Stone);
        Assert.Equal(UndoEndResult.Kept, journal.EndUnit());

        var outcome = journal.Undo(s.World);

        Assert.Equal(UndoStatus.Undone, outcome.Status);
        Assert.Equal(0, s.World.GetBlock(p0));
    }

    // ---- MoveBlocks ----

    [Fact]
    public void MoveBlocks_FromLockedFloor_ThrowsAndChangesNothing()
    {
        var s = new Setup();
        var ok = new WorldPos(1, 5, 0);
        var okTo = new WorldPos(2, 5, 0);
        var locked = new WorldPos(0, 0, 0);
        var lockedTo = new WorldPos(0, 0, 1);
        s.World.SetBlock(ok, s.Stone);
        s.World.SetBlock(locked, s.Stone);
        s.World.ProtectFloor = true;

        var moves = new List<(WorldPos From, WorldPos To)> { (ok, okTo), (locked, lockedTo) };
        Assert.Throws<InvalidOperationException>(() => s.World.MoveBlocks(moves));

        Assert.Equal(s.Stone, s.World.GetBlock(ok));
        Assert.Equal(0, s.World.GetBlock(okTo));
        Assert.Equal(s.Stone, s.World.GetBlock(locked));
        Assert.Equal(0, s.World.GetBlock(lockedTo));
    }

    // ---- EffectPlanner（push / retract） ----

    private static readonly WorldPos Origin = new(4, 0, 4);
    private static readonly WorldPos C1 = new(5, 0, 4);
    private static readonly WorldPos C2 = new(6, 0, 4);

    [Fact]
    public void Push_AlongFloor_DoesNothing()
    {
        var reg = new BlockRegistry();
        var stone = reg.Register(new BlockDefinition("test:stone", true, Gray));
        reg.Register(new BlockDefinition("test:head", true, Gray, Movable: false));
        var shape = new BlockShape("head", true, Unit, Array.Empty<ShapeArm>());
        var pistonId = reg.Register(new BlockDefinition("test:piston_block", true, Gray, "test:piston", shape, Movable: false));
        var world = new World(reg);
        world.AddChunk(new Chunk(new ChunkPos(0, 0)));

        var piston = new BehaviorDefinition("test:piston", "idle", new Dictionary<string, StateDefinition>
        {
            ["idle"] = new(null, null, new[] { new Transition(new SignalAtLeastCondition(0), "extending") }),
            ["extending"] = new(null, null, new[] { new Transition(new TimerCondition(2), "extended") })
            {
                OnEnter = new StateEffect[] { new PushEffect(NeighborDir.Front, 12, "test:head", 2) },
            },
            ["extended"] = new(null, null, Array.Empty<Transition>()),
        });
        var behaviors = new Dictionary<ushort, BehaviorDefinition> { [pistonId] = piston };
        var active = new ActiveBehaviorSet();
        world.BindBehaviors(behaviors, active);

        // y=0 のピストンと石を置く（まだ保護は無効）。ピストンは登録されて動きが走る。
        world.SetBlock(Origin, pistonId, Facing.East);
        world.SetBlock(C1, stone);
        var engine = new BehaviorEngine(world, behaviors, active, seed: 0);

        // 対照: 保護が無ければ同じ押しは計画できる
        Assert.NotNull(new EffectPlanner(world).TryPlan(Origin, new StateEffect[] { new PushEffect(NeighborDir.Front, 12, "test:head", 2) }));

        world.ProtectFloor = true;
        Assert.Null(new EffectPlanner(world).TryPlan(Origin, new StateEffect[] { new PushEffect(NeighborDir.Front, 12, "test:head", 2) }));

        for (int i = 0; i < 3; i++) engine.Tick();

        Assert.Equal(stone, world.GetBlock(C1));
        Assert.Equal(0, world.GetBlock(C2));
        Assert.Equal(pistonId, world.GetBlock(Origin));
    }

    [Fact]
    public void Retract_LockedCells_DoesNothing()
    {
        var s = new Setup();
        var planner = new EffectPlanner(s.World);

        // c1 が固定（y=0 の頭）: clear も pull もしない
        s.World.SetBlock(C1, s.Head);
        s.World.SetBlock(C2, s.Stone);
        var retract = new RetractEffect(NeighborDir.Front, "test:head", 1, 2);
        Assert.NotNull(new EffectPlanner(s.World).TryPlan(Origin, new StateEffect[] { retract }));
        s.World.ProtectFloor = true;
        var edits = planner.TryPlan(Origin, new StateEffect[] { retract });
        Assert.NotNull(edits);
        Assert.Empty(edits!);
        Assert.Equal(s.Head, s.World.GetBlock(C1));
        Assert.Equal(s.Stone, s.World.GetBlock(C2));

        // c2 が固定（c1 は空気）: 引かない
        var s2 = new Setup();
        s2.World.SetBlock(C2, s2.Stone);
        s2.World.ProtectFloor = true;
        var pull = new RetractEffect(NeighborDir.Front, null, 1, 2);
        var edits2 = new EffectPlanner(s2.World).TryPlan(Origin, new StateEffect[] { pull });
        Assert.NotNull(edits2);
        Assert.Empty(edits2!);
        Assert.Equal(0, s2.World.GetBlock(C1));
        Assert.Equal(s2.Stone, s2.World.GetBlock(C2));
    }

    // ---- FillOperation ----

    [Fact]
    public void Fill_IncludingFloor_SkipsLockedAndCountsRest()
    {
        var s = new Setup();
        // 2x2（x,z）× y=0〜1 の箱。y=0 の 4 セルは石で固定し、y=1 の 4 セルは空気。
        for (int x = 0; x <= 1; x++)
        for (int z = 0; z <= 1; z++)
            s.World.SetBlock(new WorldPos(x, 0, z), s.Stone);
        s.World.ProtectFloor = true;

        var result = FillOperation.Fill(s.World, new WorldPos(0, 0, 0), new WorldPos(1, 1, 1), FillMode.Replace, s.Dirt);

        Assert.Equal(FillReason.Ok, result.Reason);
        Assert.Equal(4, result.ChangedCount);
        for (int x = 0; x <= 1; x++)
        for (int z = 0; z <= 1; z++)
        {
            Assert.Equal(s.Stone, s.World.GetBlock(new WorldPos(x, 0, z)));
            Assert.Equal(s.Dirt, s.World.GetBlock(new WorldPos(x, 1, z)));
        }
    }

    [Fact]
    public void ReplaceBlocks_IncludingFloor_SkipsLocked()
    {
        var s = new Setup();
        var y0 = new WorldPos(0, 0, 0);
        var y1 = new WorldPos(0, 1, 0);
        s.World.SetBlock(y0, s.Stone);
        s.World.SetBlock(y1, s.Stone);
        s.World.ProtectFloor = true;

        var result = FillOperation.ReplaceBlocks(s.World, y0, y1, s.Stone, 0);

        Assert.Equal(FillReason.Ok, result.Reason);
        Assert.Equal(1, result.ChangedCount);
        Assert.Equal(s.Stone, s.World.GetBlock(y0));
        Assert.Equal(0, s.World.GetBlock(y1));
    }
}
