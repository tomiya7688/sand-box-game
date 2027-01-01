using SandBox.Core;
using Xunit;

namespace Core.Tests;

// #77: 範囲内の同種置換（ブロック A だけを B に変える）は、1 回の操作として Undo / Redo の 1 単位に載る。
public class ReplaceBlocksUndoTests
{
    private static (World World, UndoJournal Journal, ushort Stone, ushort Dirt, ushort Glass) Make()
    {
        var registry = new BlockRegistry();
        var stone = registry.Register(new BlockDefinition("test:stone", true, new Color32(128, 128, 128)));
        var dirt = registry.Register(new BlockDefinition("test:dirt", true, new Color32(100, 70, 40)));
        var glass = registry.Register(new BlockDefinition("test:glass", true, new Color32(200, 230, 255)));
        var world = new World(registry);
        world.AddChunk(new Chunk(new ChunkPos(0, 0)));
        var journal = new UndoJournal();
        world.Journal = journal;
        return (world, journal, stone, dirt, glass);
    }

    // 範囲 x=0..2, z=0..2, y=10 に石と土を交互に置き、範囲の外にも石と土を置く。
    private static void Fill(World world, ushort stone, ushort dirt)
    {
        for (int x = 0; x <= 2; x++)
        for (int z = 0; z <= 2; z++)
            world.SetBlock(new WorldPos(x, 10, z), (x + z) % 2 == 0 ? stone : dirt);
        world.SetBlock(new WorldPos(5, 10, 0), stone);
        world.SetBlock(new WorldPos(5, 10, 1), dirt);
    }

    [Fact]
    public void ReplaceBlocks_ChangesOnlyBlockA_InsideRange()
    {
        var (world, _, stone, dirt, glass) = Make();
        Fill(world, stone, dirt);

        var result = FillOperation.ReplaceBlocks(world, new WorldPos(0, 10, 0), new WorldPos(2, 10, 2), stone, glass);

        Assert.Equal(FillReason.Ok, result.Reason);
        Assert.Equal(5, result.ChangedCount);
        for (int x = 0; x <= 2; x++)
        for (int z = 0; z <= 2; z++)
        {
            var expected = (x + z) % 2 == 0 ? glass : dirt;
            Assert.Equal(expected, world.GetBlock(new WorldPos(x, 10, z)));
        }
        // 範囲の外の石と土は変わらない。
        Assert.Equal(stone, world.GetBlock(new WorldPos(5, 10, 0)));
        Assert.Equal(dirt, world.GetBlock(new WorldPos(5, 10, 1)));
    }

    [Fact]
    public void ReplaceBlocks_WholeReplacementIsOneUndoUnit_AndOneUndoRestoresIt()
    {
        var (world, journal, stone, dirt, glass) = Make();
        Fill(world, stone, dirt);
        var before = journal.UnitCount;

        var result = journal.RunUnit(world, "石を硝子に置換",
            () => FillOperation.ReplaceBlocks(world, new WorldPos(0, 10, 0), new WorldPos(2, 10, 2), stone, glass),
            out var recorded);

        Assert.Equal(UndoEndResult.Kept, recorded);
        Assert.Equal(FillReason.Ok, result.Reason);
        Assert.Equal(before + 1, journal.UnitCount);

        Assert.Equal(UndoStatus.Undone, journal.Undo(world).Status);
        for (int x = 0; x <= 2; x++)
        for (int z = 0; z <= 2; z++)
        {
            var expected = (x + z) % 2 == 0 ? stone : dirt;
            Assert.Equal(expected, world.GetBlock(new WorldPos(x, 10, z)));
        }
        Assert.Equal(before, journal.UnitCount);
    }

    [Fact]
    public void ReplaceBlocks_Redo_ReappliesTheWholeReplacement()
    {
        var (world, journal, stone, dirt, glass) = Make();
        Fill(world, stone, dirt);
        journal.RunUnit(world, "石を硝子に置換",
            () => FillOperation.ReplaceBlocks(world, new WorldPos(0, 10, 0), new WorldPos(2, 10, 2), stone, glass));
        journal.Undo(world);

        Assert.Equal(UndoStatus.Redone, journal.Redo(world).Status);

        Assert.Equal(glass, world.GetBlock(new WorldPos(0, 10, 0)));
        Assert.Equal(glass, world.GetBlock(new WorldPos(2, 10, 2)));
        Assert.Equal(dirt, world.GetBlock(new WorldPos(1, 10, 0)));
    }

    [Fact]
    public void ReplaceBlocks_UndoIsBlocked_WhenACellWasChangedAfterwards()
    {
        var (world, journal, stone, dirt, glass) = Make();
        Fill(world, stone, dirt);
        journal.RunUnit(world, "石を硝子に置換",
            () => FillOperation.ReplaceBlocks(world, new WorldPos(0, 10, 0), new WorldPos(2, 10, 2), stone, glass));

        // 置換の後に、単位の外で 1 セルだけ書き換える（記録されない）。一括の取り消しは止まり、他のセルも変えない。
        world.SetBlock(new WorldPos(0, 10, 0), dirt);

        var outcome = journal.Undo(world);

        Assert.Equal(UndoStatus.Blocked, outcome.Status);
        Assert.Contains(new WorldPos(0, 10, 0), outcome.Cells);
        Assert.Equal(glass, world.GetBlock(new WorldPos(2, 10, 2)));
        Assert.Equal(glass, world.GetBlock(new WorldPos(0, 10, 2)));
    }

    [Fact]
    public void ReplaceBlocks_RejectedByValidation_LeavesNoUnitAndNoChange()
    {
        var (world, journal, stone, dirt, glass) = Make();
        Fill(world, stone, dirt);
        journal.RunUnit(world, "前の操作", () => world.SetBlock(new WorldPos(5, 11, 0), glass));

        // 高さの外は拒否される。単位は空なので履歴に入らず、直前の操作は戻せるままになる。
        var result = journal.RunUnit(world, "範囲外の置換",
            () => FillOperation.ReplaceBlocks(world, new WorldPos(0, -1, 0), new WorldPos(2, 10, 2), stone, glass), out var recorded);

        Assert.Equal(FillReason.OutOfHeight, result.Reason);
        Assert.Equal(0, result.ChangedCount);
        Assert.Equal(UndoEndResult.Empty, recorded);
        Assert.Equal(stone, world.GetBlock(new WorldPos(0, 10, 0)));

        Assert.Equal(UndoStatus.Undone, journal.Undo(world).Status);
        Assert.Equal(0, world.GetBlock(new WorldPos(5, 11, 0)));
    }

    [Fact]
    public void ReplaceBlocks_SameFromAndTo_ChangesNothingAndMakesNoUnit()
    {
        var (world, journal, stone, dirt, _) = Make();
        Fill(world, stone, dirt);
        var before = journal.UnitCount;

        var result = journal.RunUnit(world, "同じ種類",
            () => FillOperation.ReplaceBlocks(world, new WorldPos(0, 10, 0), new WorldPos(2, 10, 2), stone, stone), out var recorded);

        Assert.Equal(0, result.ChangedCount);
        Assert.Equal(UndoEndResult.Empty, recorded);
        Assert.Equal(before, journal.UnitCount);
    }
}
