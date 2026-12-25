using SandBox.Core;
using Xunit;

namespace Core.Tests;

public class UndoMovedCapTests
{
    [Fact]
    public void Record_KeepsUnitCountAtOrBelowMaxUnits_AfterMoreThanMaxUnitsMovedUnits()
    {
        var reg = new BlockRegistry();
        var stone = reg.Register(new BlockDefinition("base:stone", true, default));
        var world = new World(reg);
        world.AddChunk(new Chunk(new ChunkPos(0, 0)));
        var journal = new UndoJournal();
        world.Journal = journal;

        int total = UndoJournal.MaxUnits + 1;
        for (int i = 0; i < total; i++)
        {
            var from = new WorldPos(i % 16, 10, i / 16);
            var to = new WorldPos(i % 16, 11, i / 16);

            journal.BeginUnit("移動");
            world.SetBlock(from, stone);
            world.MoveBlocks(new List<(WorldPos From, WorldPos To)> { (from, to) });
            journal.EndUnit();
        }

        Assert.True(journal.UnitCount <= UndoJournal.MaxUnits,
            $"UnitCount={journal.UnitCount} は MaxUnits={UndoJournal.MaxUnits} を超えた。");
    }
}
