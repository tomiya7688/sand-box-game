using SandBox.Core;
using Xunit;

namespace Core.Tests;

public class OversizeFillTests
{
    // Issue #117: 上限を超えた fill は警告を残し、変えたセルを戻す。直前の取り消しは 1 つ前の操作を戻す。
    [Fact]
    public void OversizeFill_IsWarnedAndUndoable()
    {
        var reg = new BlockRegistry();
        var stone = reg.Register(new BlockDefinition("base:stone", true, default));
        var world = new World(reg);
        world.AddChunk(new Chunk(new ChunkPos(0, 0)));
        var journal = new UndoJournal(maxCells: 20);
        world.Journal = journal;

        // 小さい fill（2x2x2 = 8 セル）は上限内なので履歴に入る。
        var small = journal.RunUnit(world, "小さい fill", () =>
            FillOperation.Fill(world, new WorldPos(0, 10, 0), new WorldPos(1, 11, 1), FillMode.Replace, stone));
        Assert.Equal(UndoEndResult.Kept, small);
        Assert.Null(journal.LastWarning);

        // 3x3x3 = 27 セルは上限（20）を超えるので、履歴に入らず、変えたセルも元へ戻る。
        var big = journal.RunUnit(world, "大きい fill", () =>
            FillOperation.Fill(world, new WorldPos(10, 10, 10), new WorldPos(12, 12, 12), FillMode.Replace, stone), out var bigResult);
        Assert.Equal(UndoEndResult.Rejected, bigResult);
        Assert.False(string.IsNullOrEmpty(journal.LastWarning));
        Assert.Equal(0, world.GetBlock(new WorldPos(11, 11, 11)));

        // 取り消しは、拒否された fill ではなく小さい fill を戻す。
        Assert.Equal(UndoStatus.Undone, journal.Undo(world).Status);
        Assert.Equal(0, world.GetBlock(new WorldPos(0, 10, 0)));
        Assert.Equal(0, world.GetBlock(new WorldPos(1, 11, 1)));
        Assert.Equal(UndoStatus.NothingToUndo, journal.Undo(world).Status);
    }
}
