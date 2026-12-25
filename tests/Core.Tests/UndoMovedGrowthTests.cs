using System.Reflection;
using SandBox.Core;
using Xunit;

namespace Core.Tests;

// Issue #103: 単位が残っている間、MoveBlocks の NoteMoved で _movedAt が際限なく増えていた。
public class UndoMovedGrowthTests
{
    private static int MovedCount(UndoJournal journal)
    {
        var field = typeof(UndoJournal).GetField("_movedAt", BindingFlags.NonPublic | BindingFlags.Instance);
        Assert.NotNull(field);
        var dict = (System.Collections.ICollection)field!.GetValue(journal)!;
        return dict.Count;
    }

    [Fact]
    public void NoteMoved_DoesNotGrowMovedHistory_BeyondCellLimit()
    {
        const int maxCells = 100;
        var reg = new BlockRegistry();
        var stone = reg.Register(new BlockDefinition("base:stone", true, default));
        var world = new World(reg);
        world.AddChunk(new Chunk(new ChunkPos(0, 0)));
        var journal = new UndoJournal(maxCells: maxCells);
        world.Journal = journal;

        journal.BeginUnit("設置");
        world.SetBlock(new WorldPos(0, 10, 0), stone);
        Assert.Equal(UndoEndResult.Kept, journal.EndUnit());

        // 単位が残ったまま、ピストンが動いた座標を N+1 件通知する。
        for (int i = 0; i < maxCells + 1; i++)
            journal.NoteMoved(new WorldPos(i % 16, 20 + i / 16, 1));

        Assert.True(MovedCount(journal) <= maxCells,
            $"_movedAt が上限 {maxCells} を超えた: {MovedCount(journal)}");
        Assert.Equal(UndoStatus.Undone, journal.Undo(world).Status);
    }

    [Fact]
    public void NoteMoved_InOpenUnit_DoesNotGrowMovedHistory_BeyondCellLimit()
    {
        const int maxCells = 100;
        var reg = new BlockRegistry();
        var stone = reg.Register(new BlockDefinition("base:stone", true, default));
        var world = new World(reg);
        world.AddChunk(new Chunk(new ChunkPos(0, 0)));
        var journal = new UndoJournal(maxCells: maxCells);
        world.Journal = journal;

        journal.BeginUnit("設置");
        world.SetBlock(new WorldPos(0, 10, 0), stone);
        for (int i = 0; i < maxCells + 1; i++)
            journal.NoteMoved(new WorldPos(i % 16, 20 + i / 16, 1));

        Assert.True(MovedCount(journal) <= maxCells,
            $"_movedAt が上限 {maxCells} を超えた: {MovedCount(journal)}");
        Assert.Equal(UndoEndResult.Kept, journal.EndUnit());
        Assert.Equal(UndoStatus.Undone, journal.Undo(world).Status);
    }
}
