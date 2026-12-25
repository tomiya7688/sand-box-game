using SandBox.Core;
using Xunit;

namespace Core.Tests;

// Issue #372: 単位の前から在った石を、同じ単位の中で別のブロックに置き換え、そのブロックを MoveBlocks で動かすと、
// 取り消しても元の石が戻らない。単位の前にあった石は、取り消しで元の石に戻る必要がある。
public class UndoRegression372Tests
{
    [Fact]
    public void Undo_RestoresPreExistingStone_WhenReplacedAndMovedInSameUnit()
    {
        var reg = new BlockRegistry();
        var stone = reg.Register(new BlockDefinition("base:stone", true, default));
        var other = reg.Register(new BlockDefinition("base:other", true, default));
        var world = new World(reg);
        world.AddChunk(new Chunk(new ChunkPos(0, 0)));
        var journal = new UndoJournal();
        world.Journal = journal;

        var a = new WorldPos(0, 10, 0);
        var c = new WorldPos(1, 10, 0);

        // 単位より前から石が在る（単位の前の状態）。
        world.SetBlock(a, stone);

        // 単位の中で、石を別のブロックに置き換え、そのブロックを A から C へ動かす。
        journal.BeginUnit("置き換えて動かす");
        world.SetBlock(a, other);
        world.MoveBlocks(new List<(WorldPos, WorldPos)> { (a, c) });
        Assert.Equal(UndoEndResult.Kept, journal.EndUnit());

        Assert.Equal(UndoStatus.Undone, journal.Undo(world).Status);

        // 期待: 単位の前にあった石が元の座標 A に戻る。
        Assert.Equal(stone, world.GetBlock(a));
        Assert.Equal(0, world.GetBlock(c));
    }
}
