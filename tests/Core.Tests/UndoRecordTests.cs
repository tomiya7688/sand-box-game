using SandBox.Core;
using Xunit;

namespace Core.Tests;

public class UndoRecordTests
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
    public void Undo_RestoresBlocks_AfterOneRecordedOperation()
    {
        var (world, stone, journal) = Make();
        var a = new WorldPos(1, 10, 1);
        var b = new WorldPos(2, 10, 1);

        journal.BeginUnit("設置");
        world.SetBlock(a, stone);
        world.SetBlock(b, stone);
        Assert.Equal(UndoEndResult.Kept, journal.EndUnit());
        Assert.Equal(1, journal.UnitCount);

        var outcome = journal.Undo(world);

        Assert.Equal(UndoStatus.Undone, outcome.Status);
        Assert.Equal(0, world.GetBlock(a));
        Assert.Equal(0, world.GetBlock(b));
        Assert.Equal(0, journal.UnitCount);
    }

    [Fact]
    public void Record_EvictsOldestUnits_BeyondCountLimit()
    {
        var (world, stone, journal) = Make();
        int total = UndoJournal.MaxUnits + 1;

        for (int i = 0; i < total; i++)
        {
            journal.BeginUnit("設置");
            world.SetBlock(new WorldPos(i % 16, i / 16, 0), stone);
            Assert.Equal(UndoEndResult.Kept, journal.EndUnit());
        }

        Assert.Equal(UndoJournal.MaxUnits, journal.UnitCount);

        for (int i = 0; i < UndoJournal.MaxUnits; i++)
            Assert.Equal(UndoStatus.Undone, journal.Undo(world).Status);

        // 最初の 1 件は捨てられているので、取り消しても戻らない（取り消せる記録が残っていない）。
        Assert.Equal(stone, world.GetBlock(new WorldPos(0, 0, 0)));
        Assert.Equal(UndoStatus.NothingToUndo, journal.Undo(world).Status);
    }

    [Fact]
    public void Record_RejectsUnit_OverCellLimit()
    {
        var (world, stone, journal) = Make(maxCells: 5);

        journal.BeginUnit("fill: 大きい");
        for (int i = 0; i < 6; i++)
            world.SetBlock(new WorldPos(i, 10, 0), stone);

        Assert.Equal(UndoEndResult.Rejected, journal.EndUnit());
        Assert.Equal(0, journal.UnitCount);
        Assert.Equal(0, journal.TotalCells);
        Assert.Equal(UndoStatus.NothingToUndo, journal.Undo(world).Status);
    }

    [Fact]
    public void Record_KeepsUnit_AtExactlyCellLimit()
    {
        var (world, stone, journal) = Make(maxCells: 5);

        journal.BeginUnit("fill: ちょうど上限");
        for (int i = 0; i < 5; i++)
            world.SetBlock(new WorldPos(i, 10, 0), stone);

        Assert.Equal(UndoEndResult.Kept, journal.EndUnit());
        Assert.Equal(1, journal.UnitCount);
        Assert.Equal(5, journal.TotalCells);
    }

    [Fact]
    public void Record_EvictsOldestUnits_WhenTotalCellsExceedLimit_AndRemainingUndoStillWorks()
    {
        var (world, stone, journal) = Make(maxCells: 10);

        // 単位 1: 4 セル、単位 2: 4 セル（合計 8）。
        journal.BeginUnit("設置 1");
        for (int i = 0; i < 4; i++)
            world.SetBlock(new WorldPos(i, 10, 0), stone);
        Assert.Equal(UndoEndResult.Kept, journal.EndUnit());

        journal.BeginUnit("設置 2");
        for (int i = 0; i < 4; i++)
            world.SetBlock(new WorldPos(i, 10, 1), stone);
        Assert.Equal(UndoEndResult.Kept, journal.EndUnit());
        Assert.Equal(2, journal.UnitCount);
        Assert.Equal(8, journal.TotalCells);

        // 単位 3: 4 セル。合計 12 > 10 なので、最も古い単位 1 が捨てられる。
        journal.BeginUnit("設置 3");
        for (int i = 0; i < 4; i++)
            world.SetBlock(new WorldPos(i, 10, 2), stone);
        Assert.Equal(UndoEndResult.Kept, journal.EndUnit());
        Assert.Equal(2, journal.UnitCount);
        Assert.Equal(8, journal.TotalCells);

        // 残っている単位 3 → 2 の順に戻る。
        Assert.Equal(UndoStatus.Undone, journal.Undo(world).Status);
        for (int i = 0; i < 4; i++)
            Assert.Equal(0, world.GetBlock(new WorldPos(i, 10, 2)));
        for (int i = 0; i < 4; i++)
            Assert.Equal(stone, world.GetBlock(new WorldPos(i, 10, 1))); // 単位 2 のセルはまだ残っている
        Assert.Equal(UndoStatus.Undone, journal.Undo(world).Status);
        for (int i = 0; i < 4; i++)
            Assert.Equal(0, world.GetBlock(new WorldPos(i, 10, 1)));

        // 単位 1 は捨てられているので、戻らず、取り消せる記録も無い。
        Assert.Equal(UndoStatus.NothingToUndo, journal.Undo(world).Status);
        for (int i = 0; i < 4; i++)
            Assert.Equal(stone, world.GetBlock(new WorldPos(i, 10, 0)));
        Assert.Equal(0, journal.TotalCells);
    }

    [Fact]
    public void Undo_StopsWithoutChanges_WhenCurrentValueDiffers()
    {
        var (world, stone, journal) = Make();
        var a = new WorldPos(1, 10, 1);
        var b = new WorldPos(2, 10, 1);

        journal.BeginUnit("設置");
        world.SetBlock(a, stone);
        world.SetBlock(b, stone);
        journal.EndUnit();

        // 記録の後に、別の操作（記録の外）で a が変わった。
        world.SetBlock(a, 0);

        var outcome = journal.Undo(world);

        Assert.Equal(UndoStatus.Blocked, outcome.Status);
        Assert.Contains(a, outcome.Cells);
        Assert.DoesNotContain(b, outcome.Cells);
        // 何も変えていないこと: b は元の値のまま、記録も残っている。
        Assert.Equal(stone, world.GetBlock(b));
        Assert.Equal(0, world.GetBlock(a));
        Assert.Equal(1, journal.UnitCount);
    }

    [Fact]
    public void Undo_StopsWithoutChanges_WhenMoveBlocksRefillsSameValueCell()
    {
        var (world, stone, journal) = Make();
        var a = new WorldPos(1, 10, 1);
        var x = new WorldPos(3, 10, 1);
        var c = new WorldPos(5, 10, 1);

        journal.BeginUnit("設置");
        world.SetBlock(a, stone);
        journal.EndUnit();

        // 記録の後に、押し出しで a の石が出て、別の石が a に入る（値は記録の後の値と同じ）。
        world.SetBlock(c, stone);
        world.MoveBlocks(new List<(WorldPos From, WorldPos To)> { (a, x) });
        world.MoveBlocks(new List<(WorldPos From, WorldPos To)> { (c, a) });
        Assert.Equal(stone, world.GetBlock(a));

        var outcome = journal.Undo(world);

        Assert.Equal(UndoStatus.Blocked, outcome.Status);
        Assert.Contains(a, outcome.Cells);
        // 何も変えていないこと: プレイヤーが置いていない石は消えず、記録も残る。
        Assert.Equal(stone, world.GetBlock(a));
        Assert.Equal(0, world.GetBlock(c));
        Assert.Equal(1, journal.UnitCount);
    }

    [Fact]
    public void Undo_StopsWithoutChanges_WhenChunkIsNotLoaded()
    {
        var (world, stone, journal) = Make();
        var a = new WorldPos(1, 10, 1);
        var b = new WorldPos(WorldPos.ChunkSize + 1, 10, 1); // 別のチャンク (1,0)
        world.AddChunk(new Chunk(new ChunkPos(1, 0)));

        journal.BeginUnit("fill: 2 チャンク");
        world.SetBlock(a, stone);
        world.SetBlock(b, stone);
        journal.EndUnit();

        world.RemoveChunk(new ChunkPos(1, 0));

        var outcome = journal.Undo(world);

        Assert.Equal(UndoStatus.ChunkNotLoaded, outcome.Status);
        Assert.Equal(stone, world.GetBlock(a));
        Assert.Equal(1, journal.UnitCount); // 単位は捨てない
    }

    [Fact]
    public void Undo_IgnoresCoords_MovedInsideSameUnit()
    {
        var (world, stone, journal) = Make();
        var a = new WorldPos(1, 10, 1);   // 単位の中で置いて、同じ単位の中で押し出す
        var b = new WorldPos(2, 10, 1);   // 単位の中で置いて、動かさない
        var x = new WorldPos(3, 10, 1);   // 押し出しの先

        journal.BeginUnit("設置と押し出し");
        world.SetBlock(a, stone);
        world.SetBlock(b, stone);
        world.MoveBlocks(new List<(WorldPos From, WorldPos To)> { (a, x) });
        Assert.Equal(UndoEndResult.Kept, journal.EndUnit());

        var outcome = journal.Undo(world);

        // 押し出しで動いた座標（a と x）は止まらない。
        Assert.Equal(UndoStatus.Undone, outcome.Status);
        Assert.Empty(outcome.Cells);
        // 単位の中で置いたブロックのうち、動かなかった b だけが戻る。
        Assert.Equal(0, world.GetBlock(b));
        // 動いた座標には触らない: 押し出された石は x に残り、a は空のままで別のブロックを消さない。
        Assert.Equal(stone, world.GetBlock(x));
        Assert.Equal(0, world.GetBlock(a));
        Assert.Equal(0, journal.UnitCount);
    }

    [Fact]
    public void RunUnit_WrapsPlacement_AndUndoRestoresIt()
    {
        var (world, stone, journal) = Make();
        var a = new WorldPos(1, 10, 1);
        var b = new WorldPos(2, 10, 1);

        int placed = journal.RunUnit("設置", () =>
        {
            world.SetBlock(a, stone);
            world.SetBlock(b, stone);
            return 2;
        });

        Assert.Equal(2, placed);
        Assert.False(journal.IsRecording);
        Assert.Equal(1, journal.UnitCount);
        Assert.Equal(UndoStatus.Undone, journal.Undo(world).Status);
        Assert.Equal(0, world.GetBlock(a));
        Assert.Equal(0, world.GetBlock(b));
    }

    [Fact]
    public void RunUnit_ClosesUnit_WhenBodyThrows_KeepsPartialCells_AndAllowsNextUnit()
    {
        var (world, stone, journal) = Make();
        var a = new WorldPos(1, 10, 1);
        var b = new WorldPos(2, 10, 1);

        Assert.Throws<InvalidOperationException>(() => journal.RunUnit("構造物", () =>
        {
            world.SetBlock(a, stone);
            throw new InvalidOperationException("途中で失敗");
        }));

        // 例外で単位が開いたままにならない。
        Assert.False(journal.IsRecording);
        Assert.Equal(1, journal.UnitCount);

        // 途中まで書かれたセルは、閉じた単位として取り消せる。
        Assert.Equal(UndoStatus.Undone, journal.Undo(world).Status);
        Assert.Equal(0, world.GetBlock(a));

        // 以後の単位は通常どおり開ける。
        journal.RunUnit("設置", () => world.SetBlock(b, stone));
        Assert.Equal(1, journal.UnitCount);
    }

    [Fact]
    public void RunUnit_EmptyBody_KeepsNothing()
    {
        var (world, _, journal) = Make();

        journal.RunUnit("何もしない", () => 0);

        Assert.Equal(0, journal.UnitCount);
        Assert.Equal(UndoStatus.NothingToUndo, journal.Undo(world).Status);
    }

    [Fact]
    public void Undo_RemovesPlacement_WhenSameCellIsPlacedAgainAfterMoveInsideUnit()
    {
        var (world, stone, journal) = Make();
        var a = new WorldPos(1, 10, 1);
        var x = new WorldPos(3, 10, 1);

        journal.BeginUnit("設置");
        world.SetBlock(a, stone);
        world.MoveBlocks(new List<(WorldPos From, WorldPos To)> { (a, x) });
        world.SetBlock(a, stone);
        Assert.Equal(UndoEndResult.Kept, journal.EndUnit());

        var outcome = journal.Undo(world);

        Assert.Equal(UndoStatus.Undone, outcome.Status);
        // 期待: 取り消しの後、a の石は残らない（空気に戻る）。
        Assert.Equal(0, world.GetBlock(a));
    }

    [Fact]
    public void Undo_RestoresMovedSourceAndAirDestination_WhenDestinationIsOverwrittenInSameUnit()
    {
        var (world, stone, journal) = Make();
        var q = new WorldPos(1, 10, 1);   // 単位の前から石が在る（動かす元）
        var p = new WorldPos(2, 10, 1);   // 単位の前は空気（動かす先）

        world.SetBlock(q, stone);         // 単位の外で置く（記録しない）

        journal.BeginUnit("移動と置き換え");
        world.MoveBlocks(new List<(WorldPos From, WorldPos To)> { (q, p) });
        world.SetBlock(p, 0);
        Assert.Equal(UndoEndResult.Kept, journal.EndUnit());

        var outcome = journal.Undo(world);

        // 期待: 単位の前の状態（Q = 石、P = 空気）に戻る。
        Assert.Equal(UndoStatus.Undone, outcome.Status);
        Assert.Equal(stone, world.GetBlock(q));
        Assert.Equal(0, world.GetBlock(p));
    }

    [Fact]
    public void Undo_DoesNotDuplicate_WhenExistingBlockIsMovedToAirInsideUnit()
    {
        var (world, stone, journal) = Make();
        var q = new WorldPos(1, 10, 1);   // 単位の前から石が在る（動かす元）
        var p = new WorldPos(2, 10, 1);   // 単位の前は空気（動かす先）

        world.SetBlock(q, stone);         // 単位の外で置く（記録しない）

        journal.BeginUnit("移動");
        world.MoveBlocks(new List<(WorldPos From, WorldPos To)> { (q, p) });
        Assert.Equal(UndoEndResult.Kept, journal.EndUnit());

        var outcome = journal.Undo(world);

        // 期待: Q = 石、P = 空気。石は 1 個のまま。
        Assert.Equal(UndoStatus.Undone, outcome.Status);
        Assert.Equal(stone, world.GetBlock(q));
        Assert.Equal(0, world.GetBlock(p));
        Assert.Equal(1, new[] { q, p }.Count(pos => world.GetBlock(pos) == stone));
    }
}
