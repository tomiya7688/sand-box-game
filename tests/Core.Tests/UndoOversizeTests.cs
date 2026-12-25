using SandBox.Core;
using Xunit;

namespace Core.Tests;

public class UndoOversizeTests
{
    // Issue #117: 上限を超えた操作は警告を残す。取り消しの結果は NothingToUndo のまま。
    [Fact]
    public void OverCellLimit_SetsWarning_AndUndoReturnsNothingToUndo()
    {
        var reg = new BlockRegistry();
        var stone = reg.Register(new BlockDefinition("base:stone", true, default));
        var world = new World(reg);
        world.AddChunk(new Chunk(new ChunkPos(0, 0)));
        var journal = new UndoJournal(maxCells: 1);
        world.Journal = journal;

        Assert.Null(journal.LastWarning);

        var result = journal.RunUnit(world, "大きい操作", () =>
        {
            world.SetBlock(new WorldPos(0, 10, 0), stone);
            world.SetBlock(new WorldPos(1, 10, 0), stone);
        });

        Assert.Equal(UndoEndResult.Rejected, result);
        Assert.False(string.IsNullOrEmpty(journal.LastWarning));
        Assert.Equal(UndoStatus.NothingToUndo, journal.Undo(world).Status);
    }
}
