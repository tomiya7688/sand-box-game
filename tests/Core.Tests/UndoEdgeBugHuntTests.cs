using SandBox.Core;
using Xunit;

namespace Core.Tests;

// 取り消しの境界: 変わったセルが無い移動単位（往復）の後でも、前の配置は取り消せること。
public class UndoEdgeBugHuntTests
{
    [Fact]
    public void Undo_AfterUnitThatMovesBlockAwayAndBack_StillUndoesPlacement()
    {
        // 空の単位（動かして戻しただけ、変わったセルが無い）は履歴に入らない。その移動で前の置く操作が「後から変わった」扱いにならないこと。
        var reg = new BlockRegistry();
        var stone = reg.Register(new BlockDefinition("base:stone", true, default));
        var world = new World(reg);
        world.AddChunk(new Chunk(new ChunkPos(0, 0)));
        var journal = new UndoJournal();
        world.Journal = journal;

        var a = new WorldPos(0, 10, 0);
        var b = new WorldPos(1, 10, 0);
        journal.RunUnit(world, "A に置く", () => world.SetBlock(a, stone));

        var result = journal.RunUnit(world, "往復させる", () =>
        {
            world.MoveBlocks(new List<(WorldPos, WorldPos)> { (a, b) });
            world.MoveBlocks(new List<(WorldPos, WorldPos)> { (b, a) });
        });
        Assert.Equal(UndoEndResult.Empty, result);
        Assert.Equal(stone, world.GetBlock(a));

        Assert.Equal(UndoStatus.Undone, journal.Undo(world).Status);
        Assert.Equal(0, world.GetBlock(a));
    }
}
