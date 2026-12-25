using SandBox.Core;
using Xunit;

namespace Core.Tests;

// #59: 単体ブロックの設置（PlayerController の「ブロックを置く」と同じ Core の呼び出し）を Undo で元に戻せることを、実際に動かして確かめる。
// PlayerController 本体は Godot に依存するため実行しない。そこで行う Core 側の操作（SinglePlacement.CanPlace → RecordUnit 相当の RunUnit → SetBlock）を同じ順に呼ぶ。
public class UndoPlacementPathTests
{
    [Fact]
    public void PlaceSingleBlock_ThenUndo_RemovesBlockAndRestoresJournalCount()
    {
        var registry = new BlockRegistry();
        var stone = registry.Register(new BlockDefinition("test:stone", true, new Color32(128, 128, 128)));
        var world = new World(registry);
        world.AddChunk(new Chunk(new ChunkPos(0, 0)));
        var journal = new UndoJournal();
        world.Journal = journal;

        var target = new WorldPos(5, 10, 5);
        int startCount = journal.UnitCount;
        Assert.Equal(PlaceableSlots.AirId, world.GetBlock(target));
        Assert.True(SinglePlacement.CanPlace(world, target));

        // 設置（PlayerController の RecordUnit と同じく、RunUnit で単位に囲む）
        var result = journal.RunUnit(world, "ブロックを置く", () => world.SetBlock(target, stone, Facing.North));
        Assert.Equal(UndoEndResult.Kept, result);
        Assert.Equal(stone, world.GetBlock(target));
        Assert.Equal(startCount + 1, journal.UnitCount);

        // Ctrl+Z 相当
        var outcome = journal.Undo(world);

        Assert.Equal(UndoStatus.Undone, outcome.Status);
        Assert.Equal(PlaceableSlots.AirId, world.GetBlock(target));
        Assert.Equal(startCount, journal.UnitCount);
    }
}
