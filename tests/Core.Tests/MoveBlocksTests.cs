using SandBox.Core;
using Xunit;

namespace Core.Tests;

public class MoveBlocksTests
{
    private static readonly Box Unit = new(new Vec3(0, 0, 0), new Vec3(1, 1, 1));

    private sealed class Fx
    {
        public BlockRegistry Reg = new();
        public ushort Faced, Plain, Mover;
        public World World = null!;
        public ActiveBehaviorSet Active = new();
        public Chunk C0 = null!, C1 = null!, CWest = null!;
    }

    private static Fx Setup()
    {
        var f = new Fx();
        f.Faced = f.Reg.Register(new BlockDefinition("test:b", true, default, null,
            new BlockShape("stairs", true, Unit, Array.Empty<ShapeArm>())));
        f.Plain = f.Reg.Register(new BlockDefinition("test:plain", true, default));
        f.Mover = f.Reg.Register(new BlockDefinition("test:mover", true, default, "test:m"));
        var def = new BehaviorDefinition("test:m", "idle", new Dictionary<string, StateDefinition>
        {
            ["idle"] = new(null, null, new List<Transition>()),
        });
        f.World = new World(f.Reg);
        f.World.BindBehaviors(new Dictionary<ushort, BehaviorDefinition> { [f.Mover] = def }, f.Active);
        f.CWest = new Chunk(new ChunkPos(-1, 0));
        f.C0 = new Chunk(new ChunkPos(0, 0));
        f.C1 = new Chunk(new ChunkPos(1, 0));
        f.World.AddChunk(f.CWest);
        f.World.AddChunk(f.C0);
        f.World.AddChunk(f.C1);
        return f;
    }

    private static void ClearDirty(Fx f)
    {
        foreach (var c in new[] { f.CWest, f.C0, f.C1 }) { c.MeshDirty = false; c.SaveDirty = false; }
    }

    private static List<(WorldPos, WorldPos)> One(WorldPos a, WorldPos b) => new() { (a, b) };

    [Fact]
    public void MoveBlocks_MovesIdFacingAndState()
    {
        var f = Setup();
        var a = new WorldPos(5, 5, 5); var b = new WorldPos(6, 5, 5);
        f.World.SetBlock(a, f.Mover);
        f.C0.SetFacing(5, 5, 5, Facing.East);
        var st = new BlockBehaviorState("idle", 7, true, 3);
        f.C0.SetBehaviorState(5, 5, 5, st);

        f.World.MoveBlocks(One(a, b));

        Assert.Equal(f.Mover, f.World.GetBlock(b));
        Assert.Equal(Facing.East, f.C0.GetFacing(6, 5, 5));
        Assert.Equal(st, f.C0.GetBehaviorState(6, 5, 5));
    }

    [Fact]
    public void MoveBlocks_ClearsSourceCompletely()
    {
        var f = Setup();
        var a = new WorldPos(5, 5, 5); var b = new WorldPos(6, 5, 5);
        f.World.SetBlock(a, f.Mover);
        f.C0.SetFacing(5, 5, 5, Facing.South);

        f.World.MoveBlocks(One(a, b));

        Assert.Equal(0, f.World.GetBlock(a));
        Assert.Null(f.C0.GetFacing(5, 5, 5));
        Assert.Null(f.C0.GetBehaviorState(5, 5, 5));
        int idx = (5 * Chunk.SizeXZ + 5) * Chunk.SizeXZ + 5;
        Assert.DoesNotContain(idx, f.C0.BehaviorStates.Keys);
        Assert.DoesNotContain(idx, f.C0.Facings.Keys);
    }

    [Fact]
    public void MoveBlocks_ReRegistersActiveSet()
    {
        var f = Setup();
        var a = new WorldPos(5, 5, 5); var b = new WorldPos(6, 5, 5);
        f.World.SetBlock(a, f.Mover);
        Assert.True(f.Active.Contains(a));

        f.World.MoveBlocks(One(a, b));

        Assert.False(f.Active.Contains(a));
        Assert.True(f.Active.Contains(b));
    }

    [Fact]
    public void MoveBlocks_BlockWithoutBehavior_CreatesNoState()
    {
        var f = Setup();
        var a = new WorldPos(5, 5, 5); var b = new WorldPos(6, 5, 5);
        f.World.SetBlock(a, f.Plain);

        f.World.MoveBlocks(One(a, b));

        Assert.Equal(f.Plain, f.World.GetBlock(b));
        Assert.Null(f.C0.GetBehaviorState(6, 5, 5));
        Assert.Empty(f.C0.BehaviorStates);
        Assert.Empty(f.Active.Positions);
    }

    [Fact]
    public void MoveBlocks_ColumnFarEndFirst_ShiftsAll()
    {
        var f = Setup();
        var faces = new[] { Facing.North, Facing.East, Facing.South };
        for (int i = 0; i < 3; i++)
        {
            var p = new WorldPos(5 + i, 5, 5);
            f.World.SetBlock(p, f.Mover);
            f.C0.SetFacing(5 + i, 5, 5, faces[i]);
            f.C0.SetBehaviorState(5 + i, 5, 5, new BlockBehaviorState("idle", i + 1, false, i));
        }

        f.World.MoveBlocks(new List<(WorldPos From, WorldPos To)>
        {
            (new WorldPos(7, 5, 5), new WorldPos(8, 5, 5)),
            (new WorldPos(6, 5, 5), new WorldPos(7, 5, 5)),
            (new WorldPos(5, 5, 5), new WorldPos(6, 5, 5)),
        });

        Assert.Equal(0, f.World.GetBlock(new WorldPos(5, 5, 5)));
        for (int i = 0; i < 3; i++)
        {
            var p = new WorldPos(6 + i, 5, 5);
            Assert.Equal(f.Mover, f.World.GetBlock(p));
            Assert.Equal(faces[i], f.C0.GetFacing(6 + i, 5, 5));
            Assert.Equal(new BlockBehaviorState("idle", i + 1, false, i), f.C0.GetBehaviorState(6 + i, 5, 5));
            Assert.True(f.Active.Contains(p));
        }
        Assert.False(f.Active.Contains(new WorldPos(5, 5, 5)));
    }

    [Fact]
    public void MoveBlocks_AcrossChunkBoundary_MarksBothChunksDirty()
    {
        var f = Setup();
        f.World.SetBlock(new WorldPos(15, 5, 5), f.Plain);
        ClearDirty(f);

        f.World.MoveBlocks(One(new WorldPos(15, 5, 5), new WorldPos(16, 5, 5)));

        Assert.True(f.C0.SaveDirty); Assert.True(f.C0.MeshDirty);
        Assert.True(f.C1.SaveDirty); Assert.True(f.C1.MeshDirty);
    }

    [Fact]
    public void MoveBlocks_AtBoundary_MarksSideNeighborMeshDirty()
    {
        var f = Setup();
        f.World.SetBlock(new WorldPos(0, 5, 5), f.Plain);
        ClearDirty(f);

        f.World.MoveBlocks(One(new WorldPos(0, 5, 5), new WorldPos(1, 5, 5)));

        Assert.True(f.CWest.MeshDirty);
    }

    [Fact]
    public void MoveBlocks_DestinationOccupied_ThrowsAndChangesNothing()
    {
        var f = Setup();
        var a = new WorldPos(5, 5, 5); var b = new WorldPos(6, 5, 5);
        f.World.SetBlock(a, f.Mover);
        f.C0.SetFacing(5, 5, 5, Facing.West);
        var st = new BlockBehaviorState("idle", 2, true, 1);
        f.C0.SetBehaviorState(5, 5, 5, st);
        f.World.SetBlock(b, f.Plain);
        ClearDirty(f);

        Assert.Throws<InvalidOperationException>(() => f.World.MoveBlocks(One(a, b)));

        Assert.Equal(f.Mover, f.World.GetBlock(a));
        Assert.Equal(f.Plain, f.World.GetBlock(b));
        Assert.Equal(Facing.West, f.C0.GetFacing(5, 5, 5));
        Assert.Equal(st, f.C0.GetBehaviorState(5, 5, 5));
        Assert.Null(f.C0.GetBehaviorState(6, 5, 5));
        Assert.True(f.Active.Contains(a));
        Assert.False(f.Active.Contains(b));
        AssertAllClean(f);
    }

    private static void AssertAllClean(Fx f)
    {
        foreach (var c in new[] { f.CWest, f.C0, f.C1 }) { Assert.False(c.MeshDirty); Assert.False(c.SaveDirty); }
    }

    [Fact]
    public void MoveBlocks_SourceAir_ThrowsAndChangesNothing()
    {
        var f = Setup();
        ClearDirty(f);

        Assert.Throws<InvalidOperationException>(() =>
            f.World.MoveBlocks(One(new WorldPos(5, 5, 5), new WorldPos(6, 5, 5))));

        Assert.Equal(0, f.World.GetBlock(new WorldPos(6, 5, 5)));
        Assert.Empty(f.Active.Positions);
        AssertAllClean(f);
    }

    [Fact]
    public void MoveBlocks_UnloadedChunk_ThrowsAndChangesNothing()
    {
        var f = Setup();
        f.World.SetBlock(new WorldPos(5, 5, 5), f.Mover);
        f.World.SetBlock(new WorldPos(8, 5, 5), f.Plain);
        ClearDirty(f);
        // 2 組目だけが違反（移動先 (32,5,5) はチャンク (2,0) で未読み込み）
        var moves = new List<(WorldPos From, WorldPos To)>
        {
            (new WorldPos(5, 5, 5), new WorldPos(6, 5, 5)),
            (new WorldPos(8, 5, 5), new WorldPos(32, 5, 5)),
        };

        Assert.Throws<InvalidOperationException>(() => f.World.MoveBlocks(moves));

        Assert.Equal(f.Mover, f.World.GetBlock(new WorldPos(5, 5, 5)));
        Assert.Equal(0, f.World.GetBlock(new WorldPos(6, 5, 5)));
        Assert.Equal(f.Plain, f.World.GetBlock(new WorldPos(8, 5, 5)));
        Assert.True(f.Active.Contains(new WorldPos(5, 5, 5)));
        Assert.False(f.Active.Contains(new WorldPos(6, 5, 5)));
        AssertAllClean(f);
    }

    [Fact]
    public void MoveBlocks_YOutOfRange_Throws()
    {
        var f = Setup();
        f.World.SetBlock(new WorldPos(5, 255, 5), f.Plain);

        Assert.Throws<ArgumentOutOfRangeException>(() =>
            f.World.MoveBlocks(One(new WorldPos(5, 255, 5), new WorldPos(5, 256, 5))));

        Assert.Equal(f.Plain, f.World.GetBlock(new WorldPos(5, 255, 5)));
    }

    [Fact]
    public void MoveBlocks_Empty_IsNoOp()
    {
        var f = Setup();
        f.World.SetBlock(new WorldPos(5, 5, 5), f.Mover);
        ClearDirty(f);

        f.World.MoveBlocks(new List<(WorldPos From, WorldPos To)>());

        Assert.Equal(f.Mover, f.World.GetBlock(new WorldPos(5, 5, 5)));
        AssertAllClean(f);
    }

    [Fact]
    public void MoveBlocks_SaveAndReload_KeepsMovedBlockAndState()
    {
        var f = Setup();
        f.World.SetBlock(new WorldPos(15, 5, 5), f.Mover);
        var st = new BlockBehaviorState("idle", 7, true, 3);
        f.C0.SetBehaviorState(15, 5, 5, st);
        // 向きは向きを持つ形のブロックだけが保存される
        f.World.SetBlock(new WorldPos(15, 5, 6), f.Faced, Facing.East);

        f.World.MoveBlocks(new List<(WorldPos From, WorldPos To)>
        {
            (new WorldPos(15, 5, 5), new WorldPos(16, 5, 5)),
            (new WorldPos(15, 5, 6), new WorldPos(16, 5, 6)),
        });

        var ser = new ChunkSerializer();
        var r0 = ser.Deserialize(ser.Serialize(f.C0, f.Reg), new ChunkPos(0, 0), f.Reg);
        var r1 = ser.Deserialize(ser.Serialize(f.C1, f.Reg), new ChunkPos(1, 0), f.Reg);
        Assert.False(r0.Corrupt); Assert.False(r1.Corrupt);
        Assert.Equal(0, r0.Chunk!.Get(15, 5, 5));
        Assert.Equal(0, r0.Chunk.Get(15, 5, 6));
        Assert.Null(r0.Chunk.GetFacing(15, 5, 6));
        Assert.Null(r0.Chunk.GetBehaviorState(15, 5, 5));
        Assert.Equal(f.Mover, r1.Chunk!.Get(0, 5, 5));
        Assert.Equal(f.Faced, r1.Chunk.Get(0, 5, 6));
        Assert.Equal(Facing.East, r1.Chunk.GetFacing(0, 5, 6));
        // Issue #441: 保留の操作は読み込みで消す（操作者は保存しないため）
        Assert.Equal(st with { InteractPending = false }, r1.Chunk.GetBehaviorState(0, 5, 5));
    }
}
