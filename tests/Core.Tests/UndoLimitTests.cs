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

        // 記録するか、変更の前に拒否する。どちらでもなければ、変更だけ残って Ctrl+Z の対象外になる。
        bool recorded = journal.UnitCount == 1;
        bool refusedWithoutChange = journal.UnitCount == 0
            && Enumerable.Range(0, 6).All(i => world.GetBlock(new WorldPos(i, 10, 0)) == 0);
        Assert.True(recorded || refusedWithoutChange,
            "上限を超えた操作が、変更を残したまま履歴に入らずに終わっている。");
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
}
