using SandBox.Core;
using Xunit;

namespace Core.Tests;

// 取り消しの境界の不具合を再現する。
// 置く → 動かす → 動かしたのを取り消す → 置いたのを取り消す、の順で、2 回目の取り消しが
// 「後から変わったブロック」で止まる。取り消した動きで値は記録どおりに戻っており、置いた単位は戻せるべき。
// 原因: UndoJournal の _movedAt は、取り消しで動きを消しても消えないため、古い移動の時刻が残る。
public class UndoBugHuntTests
{
    [Fact]
    public void Undo_AfterUndoOfMove_StillUndoesPlacement()
    {
        var reg = new BlockRegistry();
        var stone = reg.Register(new BlockDefinition("base:stone", true, default));
        var world = new World(reg);
        world.AddChunk(new Chunk(new ChunkPos(0, 0)));
        var journal = new UndoJournal();
        world.Journal = journal;

        var p = new WorldPos(0, 10, 0);
        var q = new WorldPos(1, 10, 0);

        journal.RunUnit(world, "置く", () => world.SetBlock(p, stone));
        journal.RunUnit(world, "動かす", () => world.MoveBlocks(new List<(WorldPos, WorldPos)> { (p, q) }));
        Assert.Equal(UndoStatus.Undone, journal.Undo(world).Status);
        Assert.Equal(stone, world.GetBlock(p));

        // 動かしたあとの取り消しで元に戻った。置いた単位の取り消しは、今の値が記録と一致するので通るべき。
        Assert.Equal(UndoStatus.Undone, journal.Undo(world).Status);
        Assert.Equal(0, world.GetBlock(p));
        Assert.Equal(0, world.GetBlock(q));
    }

    // 取り消した単位より後（単位の外）の移動の記録は残す。消すと、別の石を置いた石として取り消してしまう。
    [Fact]
    public void Undo_KeepsMoveRecordsMadeAfterTheUndoneUnit()
    {
        var reg = new BlockRegistry();
        var stone = reg.Register(new BlockDefinition("base:stone", true, default));
        var world = new World(reg);
        world.AddChunk(new Chunk(new ChunkPos(0, 0)));
        var journal = new UndoJournal();
        world.Journal = journal;

        var p0 = new WorldPos(0, 10, 0);
        var p1 = new WorldPos(1, 10, 0);
        var p2 = new WorldPos(2, 10, 0);
        var q = new WorldPos(1, 11, 0);
        var r = new WorldPos(1, 12, 0);

        journal.RunUnit(world, "A", () => world.SetBlock(p1, stone));
        world.SetBlock(p0, stone);
        // p1 は石のままなので、B の差分には入らない。
        journal.RunUnit(world, "B", () => world.MoveBlocks(new List<(WorldPos, WorldPos)> { (p1, p2), (p0, p1) }));
        world.SetBlock(r, stone);
        world.MoveBlocks(new List<(WorldPos, WorldPos)> { (p1, q), (r, p1) });

        Assert.Equal(UndoStatus.Undone, journal.Undo(world).Status);

        // p1 にあるのは r から来た別の石。
        var outcome = journal.Undo(world);
        Assert.Equal(UndoStatus.Blocked, outcome.Status);
        Assert.Equal(new[] { p1 }, outcome.Cells);
        Assert.Equal(stone, world.GetBlock(p1));
    }

    // 上限を超えて元へ戻した単位の移動は、無かったことにする。残すと、前の単位の取り消しが止まる。
    [Fact]
    public void Undo_AfterRejectedMoveIsRolledBack_StillUndoesPlacement()
    {
        var reg = new BlockRegistry();
        var stone = reg.Register(new BlockDefinition("base:stone", true, default));
        var world = new World(reg);
        world.AddChunk(new Chunk(new ChunkPos(0, 0)));
        var journal = new UndoJournal(maxCells: 1);
        world.Journal = journal;

        var p = new WorldPos(0, 10, 0);
        var q = new WorldPos(1, 10, 0);

        journal.RunUnit(world, "置く", () => world.SetBlock(p, stone));
        var result = journal.RunUnit(world, "動かす",
            () => { world.MoveBlocks(new List<(WorldPos, WorldPos)> { (p, q) }); });
        Assert.Equal(UndoEndResult.Rejected, result);
        Assert.Equal(stone, world.GetBlock(p));
        Assert.Equal(0, world.GetBlock(q));

        Assert.Equal(UndoStatus.Undone, journal.Undo(world).Status);
        Assert.Equal(0, world.GetBlock(p));
    }
}
