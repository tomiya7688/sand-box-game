using SandBox.Core;
using Xunit;

namespace Core.Tests;

public class EffectPlannerTests
{
    private static readonly Color32 Gray = new(128, 128, 128);
    private static readonly WorldPos P = new(5, 5, 5);

    private sealed class Rig
    {
        public World World { get; }
        public EffectPlanner Planner { get; }
        public ushort Stone { get; }
        public ushort Wall { get; }
        public ushort Head { get; }

        public Rig(bool loadChunk1 = true)
        {
            var registry = new BlockRegistry();
            Stone = registry.Register(new BlockDefinition("test:stone", true, Gray));
            // 向きを保存させるため、wall も head も向きを持つ形にする（SetBlock は向き有りの形だけ向きを保存する）。
            var shape = new BlockShape("head", true, new Box(new Vec3(0, 0, 0), new Vec3(1, 1, 1)), Array.Empty<ShapeArm>());
            Wall = registry.Register(new BlockDefinition("test:wall", true, Gray, Shape: shape, Movable: false));
            Head = registry.Register(new BlockDefinition("test:head", true, Gray, Shape: shape));
            World = new World(registry);
            World.AddChunk(new Chunk(new ChunkPos(0, 0)));
            if (loadChunk1) World.AddChunk(new Chunk(new ChunkPos(1, 0)));
            Planner = new EffectPlanner(World);
        }

        public void Piston(WorldPos pos, Facing f) => World.SetBlock(pos, Wall, f);
    }

    private static PushEffect Push(NeighborDir d = NeighborDir.Front, int limit = 3, string? fill = "test:head", int ticks = 4)
        => new(d, limit, fill, ticks);

    private static RetractEffect Retract(NeighborDir d = NeighborDir.Front, string? clear = "test:head", int pull = 0, int ticks = 4)
        => new(d, clear, pull, ticks);

    private static IReadOnlyList<PlannedEdit>? Plan(Rig r, WorldPos origin, params StateEffect[] effects)
        => r.Planner.TryPlan(origin, effects);

    [Fact]
    public void Push_OneBlock_MovesAndPlacesFill()
    {
        var r = new Rig();
        r.Piston(P, Facing.East);
        r.World.SetBlock(new WorldPos(6, 5, 5), r.Stone);
        var plan = Plan(r, P, Push(ticks: 7));
        Assert.NotNull(plan);
        Assert.Equal(2, plan!.Count);
        var move = Assert.IsType<MoveEdit>(plan[0]);
        var m = Assert.Single(move.Moves);
        Assert.Equal(new PlannedMove(new WorldPos(6, 5, 5), new WorldPos(7, 5, 5), r.Stone, 7), m);
        var place = Assert.IsType<PlaceEdit>(plan[1]);
        Assert.Equal(new WorldPos(6, 5, 5), place.Pos);
        Assert.Equal(r.Head, place.BlockId);
    }

    [Fact]
    public void Push_ExactlyLimitBlocks_Succeeds()
    {
        var r = new Rig();
        r.Piston(P, Facing.East);
        for (int x = 6; x <= 8; x++) r.World.SetBlock(new WorldPos(x, 5, 5), r.Stone);
        var plan = Plan(r, P, Push(limit: 3));
        Assert.NotNull(plan);
        var move = Assert.IsType<MoveEdit>(plan![0]);
        Assert.Equal(new[] { (8, 9), (7, 8), (6, 7) }, move.Moves.Select(m => (m.From.X, m.To.X)).ToArray());
    }

    [Fact]
    public void Push_LimitPlusOne_Fails()
    {
        var r = new Rig();
        r.Piston(P, Facing.East);
        for (int x = 6; x <= 9; x++) r.World.SetBlock(new WorldPos(x, 5, 5), r.Stone);
        Assert.Null(Plan(r, P, Push(limit: 3)));
    }

    [Fact]
    public void Push_ContainsImmovable_Fails()
    {
        var r = new Rig();
        r.Piston(P, Facing.East);
        r.World.SetBlock(new WorldPos(6, 5, 5), r.Stone);
        r.World.SetBlock(new WorldPos(7, 5, 5), r.Wall);
        Assert.Null(Plan(r, P, Push()));
    }

    [Fact]
    public void Push_EmptyColumn_OnlyPlacesFill()
    {
        var r = new Rig();
        r.Piston(P, Facing.East);
        var plan = Plan(r, P, Push());
        Assert.NotNull(plan);
        var place = Assert.IsType<PlaceEdit>(Assert.Single(plan!));
        Assert.Equal(new WorldPos(6, 5, 5), place.Pos);
    }

    [Fact]
    public void Push_EmptyColumn_NullFill_IsEmptySuccess()
    {
        var r = new Rig();
        r.Piston(P, Facing.East);
        var plan = Plan(r, P, Push(fill: null));
        Assert.NotNull(plan);
        Assert.Empty(plan!);
    }

    [Fact]
    public void Push_NullOrUnknownFill_MovesButPlacesNothing()
    {
        var r = new Rig();
        r.Piston(P, Facing.East);
        r.World.SetBlock(new WorldPos(6, 5, 5), r.Stone);
        foreach (var fill in new string?[] { null, "test:nonexistent" })
        {
            var plan = Plan(r, P, Push(fill: fill));
            Assert.NotNull(plan);
            Assert.IsType<MoveEdit>(Assert.Single(plan!));
        }
    }

    [Fact]
    public void Push_EndCellOutOfHeight_Fails()
    {
        var r = new Rig();
        r.Piston(new WorldPos(5, 255, 5), Facing.East);
        Assert.Null(Plan(r, new WorldPos(5, 255, 5), Push(NeighborDir.Up)));

        r.Piston(new WorldPos(5, 254, 5), Facing.East);
        r.World.SetBlock(new WorldPos(5, 255, 5), r.Stone);
        Assert.Null(Plan(r, new WorldPos(5, 254, 5), Push(NeighborDir.Up)));
    }

    [Fact]
    public void Push_EndCellInUnloadedChunk_Fails()
    {
        var r = new Rig(loadChunk1: false);
        var p = new WorldPos(14, 5, 5);
        r.Piston(p, Facing.East);
        r.World.SetBlock(new WorldPos(15, 5, 5), r.Stone);
        // c1 = (15,5,5) の石の先 (16,5,5) が未読み込みチャンク。
        Assert.Null(Plan(r, p, Push()));
    }

    [Fact]
    public void Push_AcrossChunkBoundary_Succeeds()
    {
        var r = new Rig();
        var p = new WorldPos(13, 5, 5);
        r.Piston(p, Facing.East);
        r.World.SetBlock(new WorldPos(14, 5, 5), r.Stone);
        r.World.SetBlock(new WorldPos(15, 5, 5), r.Stone);
        var plan = Plan(r, p, Push());
        Assert.NotNull(plan);
        var move = Assert.IsType<MoveEdit>(plan![0]);
        Assert.Equal(new[] { (15, 16), (14, 15) }, move.Moves.Select(m => (m.From.X, m.To.X)).ToArray());
    }

    [Fact]
    public void Push_RelativeDir_UsesFacing()
    {
        var r = new Rig();
        r.Piston(P, Facing.South);
        r.World.SetBlock(new WorldPos(5, 5, 6), r.Stone);
        var move = Assert.IsType<MoveEdit>(Plan(r, P, Push(NeighborDir.Front))![0]);
        Assert.Equal(new WorldPos(5, 5, 7), Assert.Single(move.Moves).To);

        var r2 = new Rig();
        r2.Piston(P, Facing.North);
        r2.World.SetBlock(new WorldPos(6, 5, 5), r2.Stone);
        var move2 = Assert.IsType<MoveEdit>(Plan(r2, P, Push(NeighborDir.Right))![0]);
        Assert.Equal(new WorldPos(7, 5, 5), Assert.Single(move2.Moves).To);
    }

    [Fact]
    public void Push_FillInheritsPistonFacing()
    {
        foreach (var f in new[] { Facing.North, Facing.East, Facing.South, Facing.West })
        {
            var r = new Rig();
            r.Piston(P, f);
            var plan = Plan(r, P, Push());
            var place = Assert.IsType<PlaceEdit>(Assert.Single(plan!));
            Assert.Equal(f, place.Facing);
        }
    }

    private static (ushort Id, Facing? Facing, BlockBehaviorState? State)[] Snapshot(Rig r, IEnumerable<WorldPos> cells)
        => cells.Select(c =>
        {
            var chunk = r.World.GetChunk(c.Chunk)!;
            return (r.World.GetBlock(c), r.World.GetFacing(c), chunk.GetBehaviorState(c.LocalX, c.Y, c.LocalZ));
        }).ToArray();

    [Fact]
    public void TryPlan_NeverMutatesWorld()
    {
        var r = new Rig();
        r.Piston(P, Facing.East);
        r.World.SetBlock(new WorldPos(6, 5, 5), r.Stone);
        r.World.SetBlock(new WorldPos(7, 5, 5), r.Head, Facing.South);
        r.World.GetChunk(new ChunkPos(0, 0))!.SetBehaviorState(7, 5, 5, new BlockBehaviorState("s", 3, false, 0));
        var cells = Enumerable.Range(4, 8).Select(x => new WorldPos(x, 5, 5)).ToArray();
        var c0 = r.World.GetChunk(new ChunkPos(0, 0))!;
        var c1 = r.World.GetChunk(new ChunkPos(1, 0))!;
        c0.MeshDirty = false; c0.SaveDirty = false; c1.MeshDirty = false; c1.SaveDirty = false;

        var before = Snapshot(r, cells);
        Assert.NotNull(Plan(r, P, Push(), Retract()));                 // 成功
        Assert.Null(Plan(r, P, Push(limit: 1)));                       // 失敗
        Assert.Equal(before, Snapshot(r, cells));
        Assert.False(c0.MeshDirty); Assert.False(c0.SaveDirty);
        Assert.False(c1.MeshDirty); Assert.False(c1.SaveDirty);
    }

    [Fact]
    public void Retract_ClearsMatchingBlock()
    {
        var r = new Rig();
        r.Piston(P, Facing.East);
        r.World.SetBlock(new WorldPos(6, 5, 5), r.Head, Facing.East);
        var plan = Plan(r, P, Retract());
        var place = Assert.IsType<PlaceEdit>(Assert.Single(plan!));
        Assert.Equal(new PlaceEdit(new WorldPos(6, 5, 5), 0, Facing.North), place);
    }

    [Fact]
    public void Retract_NeighborNotClear_IsEmptySuccess()
    {
        var r = new Rig();
        r.Piston(P, Facing.East);
        r.World.SetBlock(new WorldPos(6, 5, 5), r.Stone);
        var plan = Plan(r, P, Retract());
        Assert.NotNull(plan);
        Assert.Empty(plan!);

        r.World.SetBlock(new WorldPos(6, 5, 5), 0);
        var plan2 = Plan(r, P, Retract());
        Assert.NotNull(plan2);
        Assert.Empty(plan2!);
    }

    [Fact]
    public void Retract_PullOne_MovesBlockBeyond()
    {
        var r = new Rig();
        r.Piston(P, Facing.East);
        r.World.SetBlock(new WorldPos(6, 5, 5), r.Head, Facing.East);
        r.World.SetBlock(new WorldPos(7, 5, 5), r.Stone);
        var plan = Plan(r, P, Retract(pull: 1, ticks: 6));
        Assert.Equal(2, plan!.Count);
        Assert.IsType<PlaceEdit>(plan[0]);
        var move = Assert.IsType<MoveEdit>(plan[1]);
        Assert.Equal(new PlannedMove(new WorldPos(7, 5, 5), new WorldPos(6, 5, 5), r.Stone, 6), Assert.Single(move.Moves));
    }

    [Fact]
    public void Retract_PullOne_BeyondImmovable_ClearsOnly()
    {
        var r = new Rig();
        r.Piston(P, Facing.East);
        r.World.SetBlock(new WorldPos(6, 5, 5), r.Head, Facing.East);
        r.World.SetBlock(new WorldPos(7, 5, 5), r.Wall);
        Assert.IsType<PlaceEdit>(Assert.Single(Plan(r, P, Retract(pull: 1))!));
    }

    [Fact]
    public void Retract_PullOne_BeyondAirOrUnloaded_ClearsOnly()
    {
        var r = new Rig();
        r.Piston(P, Facing.East);
        r.World.SetBlock(new WorldPos(6, 5, 5), r.Head, Facing.East);
        Assert.IsType<PlaceEdit>(Assert.Single(Plan(r, P, Retract(pull: 1))!));

        var r2 = new Rig(loadChunk1: false);
        var p = new WorldPos(13, 5, 5);
        r2.Piston(p, Facing.East);
        r2.World.SetBlock(new WorldPos(14, 5, 5), r2.Head, Facing.East);
        // c2 = (15,5,5) は読み込み済みの空気、さらに c1 を (15,5,5) にして c2 を未読み込みにする。
        Assert.IsType<PlaceEdit>(Assert.Single(Plan(r2, p, Retract(pull: 1))!));
        var p2 = new WorldPos(14, 5, 5);
        r2.World.SetBlock(p2, r2.Wall, Facing.East);
        r2.World.SetBlock(new WorldPos(15, 5, 5), r2.Head, Facing.East);
        Assert.IsType<PlaceEdit>(Assert.Single(Plan(r2, p2, Retract(pull: 1))!));
    }

    [Fact]
    public void Retract_PullZero_DoesNotPull()
    {
        var r = new Rig();
        r.Piston(P, Facing.East);
        r.World.SetBlock(new WorldPos(6, 5, 5), r.Head, Facing.East);
        r.World.SetBlock(new WorldPos(7, 5, 5), r.Stone);
        Assert.IsType<PlaceEdit>(Assert.Single(Plan(r, P, Retract(pull: 0))!));
    }

    [Fact]
    public void Retract_NullClear_IsEmptySuccess()
    {
        var r = new Rig();
        r.Piston(P, Facing.East);
        r.World.SetBlock(new WorldPos(6, 5, 5), r.Head, Facing.East);
        var plan = Plan(r, P, Retract(clear: null));
        Assert.NotNull(plan);
        Assert.Empty(plan!);
    }

    [Fact]
    public void Retract_NullClear_PullOne_PullsFrontBlock()
    {
        var r = new Rig();
        r.Piston(P, Facing.East);
        r.World.SetBlock(new WorldPos(7, 5, 5), r.Stone);
        var plan = Plan(r, P, Retract(clear: null, pull: 1, ticks: 6));
        var move = Assert.IsType<MoveEdit>(Assert.Single(plan!));
        Assert.Equal(new PlannedMove(new WorldPos(7, 5, 5), new WorldPos(6, 5, 5), r.Stone, 6), Assert.Single(move.Moves));
    }

    [Fact]
    public void Retract_NullClear_PullOne_FrontOccupied_IsEmptySuccess()
    {
        var r = new Rig();
        r.Piston(P, Facing.East);
        r.World.SetBlock(new WorldPos(6, 5, 5), r.Head, Facing.East);
        r.World.SetBlock(new WorldPos(7, 5, 5), r.Stone);
        var plan = Plan(r, P, Retract(clear: null, pull: 1));
        Assert.NotNull(plan);
        Assert.Empty(plan!);
    }

    [Fact]
    public void MultipleEffects_PlannedSequentially()
    {
        var r = new Rig();
        r.Piston(P, Facing.East);
        var plan = Plan(r, P, Push(), Retract());
        Assert.NotNull(plan);
        Assert.Equal(2, plan!.Count);
        Assert.Equal(r.Head, Assert.IsType<PlaceEdit>(plan[0]).BlockId);
        Assert.Equal(0, Assert.IsType<PlaceEdit>(plan[1]).BlockId);
    }

    [Fact]
    public void MultipleEffects_SecondFails_WholePlanFails()
    {
        var r = new Rig();
        r.Piston(P, Facing.East);
        r.World.SetBlock(new WorldPos(6, 5, 5), r.Stone);
        // 1 つ目は石 1 個を押して成功。2 つ目は上向きで y=255 の外へ出て失敗。
        r.Piston(new WorldPos(5, 255, 5), Facing.East);
        Assert.NotNull(Plan(r, P, Push()));
        Assert.Null(Plan(r, P, Push(), Push(NeighborDir.Front, limit: 0)));
    }
}
