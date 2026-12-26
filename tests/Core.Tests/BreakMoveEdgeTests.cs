using SandBox.Core;
using Xunit;

namespace Core.Tests;

/// <summary>
/// ブロックを壊す（SetBlock で空気にする）と移動（MoveBlocks）の境界を確かめる。
/// 既存の MoveBlocksTests が扱う「移動先が埋まっている（単独）」「移動元が空気」は重複させない。
/// </summary>
public class BreakMoveEdgeTests
{
    private static readonly Box Unit = new(new Vec3(0, 0, 0), new Vec3(1, 1, 1));

    private sealed class Fx
    {
        public BlockRegistry Reg = new();
        public ushort Plain, Mover;
        public World World = null!;
        public ActiveBehaviorSet Active = new();
        public Chunk C0 = null!, C1 = null!;
    }

    private static Fx Setup()
    {
        var f = new Fx();
        f.Plain = f.Reg.Register(new BlockDefinition("test:plain", true, default));
        f.Mover = f.Reg.Register(new BlockDefinition("test:mover", true, default, "test:m"));
        var def = new BehaviorDefinition("test:m", "idle", new Dictionary<string, StateDefinition>
        {
            ["idle"] = new(null, null, new List<Transition>()),
        });
        f.World = new World(f.Reg);
        f.World.BindBehaviors(new Dictionary<ushort, BehaviorDefinition> { [f.Mover] = def }, f.Active);
        f.C0 = new Chunk(new ChunkPos(0, 0));
        f.C1 = new Chunk(new ChunkPos(1, 0));
        f.World.AddChunk(f.C0);
        f.World.AddChunk(f.C1);
        return f;
    }

    private static void ClearDirty(Fx f)
    {
        foreach (var c in new[] { f.C0, f.C1 }) { c.MeshDirty = false; c.SaveDirty = false; }
    }

    // ---- 移動先が埋まっている（境界・連鎖の順序） ----

    [Fact]
    public void MoveBlocks_IntoOccupiedCellInOtherChunk_ThrowsAndChangesNothing()
    {
        var f = Setup();
        // 移動先 (16,5,5) はチャンク (1,0) の中。そこに別のブロックがある。
        var a = new WorldPos(15, 5, 5); var b = new WorldPos(16, 5, 5);
        f.World.SetBlock(a, f.Mover);
        f.World.SetBlock(b, f.Plain);
        ClearDirty(f);

        Assert.Throws<InvalidOperationException>(() => f.World.MoveBlocks(new List<(WorldPos, WorldPos)> { (a, b) }));

        Assert.Equal(f.Mover, f.World.GetBlock(a));
        Assert.Equal(f.Plain, f.World.GetBlock(b));
        Assert.True(f.Active.Contains(a));
        Assert.False(f.C0.MeshDirty);
        Assert.False(f.C1.SaveDirty);
    }

    [Fact]
    public void MoveBlocks_ChainOrder_VacatedCellCountsAsFree_OnlyWhenMovedFirst()
    {
        var f = Setup();
        // b にあるブロックを c へ、a のブロックを b へ。
        var a = new WorldPos(5, 5, 5); var b = new WorldPos(6, 5, 5); var c = new WorldPos(7, 5, 5);
        f.World.SetBlock(a, f.Mover);
        f.World.SetBlock(b, f.Plain);

        // 順序 1: 先に b を空けると、a -> b は空き先への移動として通る
        f.World.MoveBlocks(new List<(WorldPos, WorldPos)> { (b, c), (a, b) });
        Assert.Equal(f.Plain, f.World.GetBlock(c));
        Assert.Equal(f.Mover, f.World.GetBlock(b));
        Assert.Equal(0, f.World.GetBlock(a));
    }

    [Fact]
    public void MoveBlocks_ChainOrder_ReversedInto_OccupiedCell_Throws()
    {
        var f = Setup();
        var a = new WorldPos(5, 5, 5); var b = new WorldPos(6, 5, 5); var c = new WorldPos(7, 5, 5);
        f.World.SetBlock(a, f.Mover);
        f.World.SetBlock(b, f.Plain);
        ClearDirty(f);

        // 順序 2: a -> b が先だと、b はまだ埋まっているので違反。何も変えない。
        Assert.Throws<InvalidOperationException>(() =>
            f.World.MoveBlocks(new List<(WorldPos, WorldPos)> { (a, b), (b, c) }));

        Assert.Equal(f.Mover, f.World.GetBlock(a));
        Assert.Equal(f.Plain, f.World.GetBlock(b));
        Assert.Equal(0, f.World.GetBlock(c));
        Assert.True(f.Active.Contains(a));
    }

    // ---- 同じマスへの移動 ----

    [Fact]
    public void MoveBlocks_SameCell_NoChangeAndNoThrow()
    {
        var f = Setup();
        var a = new WorldPos(5, 5, 5);
        f.World.SetBlock(a, f.Mover);
        f.C0.SetFacing(5, 5, 5, Facing.East);
        var st = new BlockBehaviorState("idle", 7, true, 3);
        f.C0.SetBehaviorState(5, 5, 5, st);
        ClearDirty(f);

        // 期待: 変化なし・例外なし。
        f.World.MoveBlocks(new List<(WorldPos, WorldPos)> { (a, a) });

        Assert.Equal(f.Mover, f.World.GetBlock(a));
        Assert.Equal(Facing.East, f.C0.GetFacing(5, 5, 5));
        Assert.Equal(st, f.C0.GetBehaviorState(5, 5, 5));
        Assert.True(f.Active.Contains(a));
    }

    // ---- 世界の一番上（y = 255） ----

    [Fact]
    public void SetBlock_BreakTopCell_Y255_BecomesAirAndClearsActive()
    {
        var f = Setup();
        var top = new WorldPos(5, Chunk.Height - 1, 5);
        f.World.SetBlock(top, f.Mover);
        Assert.True(f.Active.Contains(top));
        ClearDirty(f);

        // 壊す = 空気にする。y = 255 でも例外なく、動きの登録も外れる。
        f.World.SetBlock(top, 0);

        Assert.Equal(0, f.World.GetBlock(top));
        Assert.False(f.Active.Contains(top));
        Assert.True(f.C0.MeshDirty);
        Assert.True(f.C0.SaveDirty);
    }

    [Fact]
    public void MoveBlocks_FromTopCell_Y255_MovesDown()
    {
        var f = Setup();
        var top = new WorldPos(5, Chunk.Height - 1, 5);
        var below = new WorldPos(5, Chunk.Height - 2, 5);
        f.World.SetBlock(top, f.Plain);

        f.World.MoveBlocks(new List<(WorldPos, WorldPos)> { (top, below) });

        Assert.Equal(0, f.World.GetBlock(top));
        Assert.Equal(f.Plain, f.World.GetBlock(below));
    }

    [Fact]
    public void MoveBlocks_ToAboveTop_Y256_ThrowsAndChangesNothing()
    {
        var f = Setup();
        var top = new WorldPos(5, Chunk.Height - 1, 5);
        var outside = new WorldPos(5, Chunk.Height, 5);
        f.World.SetBlock(top, f.Plain);

        Assert.Throws<ArgumentOutOfRangeException>(() =>
            f.World.MoveBlocks(new List<(WorldPos, WorldPos)> { (top, outside) }));

        Assert.Equal(f.Plain, f.World.GetBlock(top));
    }
}
