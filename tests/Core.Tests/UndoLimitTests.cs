using SandBox.Core;
using Xunit;

namespace Core.Tests;

// Issue #117: 上限を超えた 1 操作は、変更を残したまま履歴に入らないと、次の Ctrl+Z が別の操作を戻す。
public class UndoLimitTests
{
    private static (World world, ushort stone, UndoJournal journal) Make(int maxUnits = UndoJournal.MaxUnits, int maxCells = UndoJournal.MaxCells)
    {
        var reg = new BlockRegistry();
        var stone = reg.Register(new BlockDefinition("base:stone", true, default));
        var world = new World(reg);
        world.AddChunk(new Chunk(new ChunkPos(0, 0)));
        var journal = new UndoJournal(maxUnits, maxCells);
        world.Journal = journal;
        return (world, stone, journal);
    }

    [Fact]
    public void RunUnit_OverCellLimit_IsRefused_AndLeavesNoPartialChange()
    {
        var (world, stone, journal) = Make(maxCells: 5);

        // 上限（5）より大きい 1 操作（6 セル）。
        journal.RunUnit(world, "fill: 大きい", () =>
        {
            for (int i = 0; i < 6; i++)
                world.SetBlock(new WorldPos(i, 10, 0), stone);
        });

        // world 版は上限超えの単位を入れず、書いたセルを元の値へ戻す（UndoJournal.EndUnitOrRollBack）。
        // 履歴に入らず、変更も残らないことを厳密に確かめる。
        Assert.Equal(0, journal.UnitCount);
        for (int i = 0; i < 6; i++)
            Assert.Equal(0, world.GetBlock(new WorldPos(i, 10, 0)));
    }

    [Fact]
    public void RunUnit_OverCellLimit_DoesNotMakeNextUndoRevertAnotherOperation()
    {
        var (world, stone, journal) = Make(maxCells: 5);

        // 直前の正常な操作（2 セル）。
        journal.RunUnit(world, "設置 A", () =>
        {
            world.SetBlock(new WorldPos(0, 10, 2), stone);
            world.SetBlock(new WorldPos(1, 10, 2), stone);
        });

        // 上限を超える操作。
        journal.RunUnit(world, "fill: 大きい", () =>
        {
            for (int i = 0; i < 6; i++)
                world.SetBlock(new WorldPos(i, 10, 0), stone);
        });

        // 次の Ctrl+Z は、超えた操作ではなく「設置 A」を戻すべき。超えた操作の変更は残ったままにしない。
        Assert.Equal(UndoStatus.Undone, journal.Undo(world).Status);
        Assert.Equal(0, world.GetBlock(new WorldPos(0, 10, 2)));
        Assert.Equal(0, world.GetBlock(new WorldPos(1, 10, 2)));
        Assert.Equal(0, journal.UnitCount);
        for (int i = 0; i < 6; i++)
            Assert.Equal(0, world.GetBlock(new WorldPos(i, 10, 0)));
    }

    // 呼び出し元が拒否の表示を出せるように、結果を返す。
    [Fact]
    public void RunUnit_ReturnsRejected_WhenOverCellLimit_AndKept_Otherwise()
    {
        var (world, stone, journal) = Make(maxCells: 1);

        var placed = journal.RunUnit(world, "1 セル", () =>
        {
            world.SetBlock(new WorldPos(0, 10, 0), stone);
            return 7;
        }, out var kept);
        var rejected = journal.RunUnit(world, "2 セル", () =>
        {
            world.SetBlock(new WorldPos(1, 10, 0), stone);
            world.SetBlock(new WorldPos(2, 10, 0), stone);
        });

        Assert.Equal(7, placed);
        Assert.Equal(UndoEndResult.Kept, kept);
        Assert.Equal(UndoEndResult.Rejected, rejected);
    }

    // 文字列版 RunUnit も、上限超えの結果を呼び出し元に返す（world 版と同じ）。捨てると、変更が残って取り消せなくなる。
    [Fact]
    public void RunUnit_StringVersion_ReturnsRejected_WhenOverCellLimit()
    {
        var (world, stone, journal) = Make(maxCells: 1);

        journal.RunUnit("2 セル（文字列版）", () =>
        {
            world.SetBlock(new WorldPos(0, 10, 0), stone);
            world.SetBlock(new WorldPos(1, 10, 0), stone);
            return 3;
        }, out var result);

        Assert.Equal(UndoEndResult.Rejected, result);
        Assert.Equal(0, journal.UnitCount);
    }

    // 値を返さない文字列版も、上限超えの結果を捨てない（Issue #412）。
    [Fact]
    public void RunUnit_StringActionVersion_ReturnsRejected_WhenOverCellLimit()
    {
        var (world, stone, journal) = Make(maxCells: 1);

        UndoEndResult result = journal.RunUnit("2 セル（文字列版・値なし）", () =>
        {
            world.SetBlock(new WorldPos(0, 10, 0), stone);
            world.SetBlock(new WorldPos(1, 10, 0), stone);
        });

        Assert.Equal(UndoEndResult.Rejected, result);
    }
}
