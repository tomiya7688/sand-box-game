using SandBox.Core;
using Xunit;

namespace Core.Tests;

// #50: 編集操作の単位で持つ Undo / Redo。(a) 1 操作 = 1 単位、(b) 差分、(c) 未読み込みチャンク、(d) 保存、上限。
public class UndoRedoTests
{
    private static (World World, UndoJournal Journal, ushort Stone, ushort Dirt) Make(int maxUnits = UndoJournal.MaxUnits)
    {
        var registry = new BlockRegistry();
        var stone = registry.Register(new BlockDefinition("test:stone", true, new Color32(128, 128, 128)));
        var dirt = registry.Register(new BlockDefinition("test:dirt", true, new Color32(100, 70, 40)));
        var world = new World(registry);
        world.AddChunk(new Chunk(new ChunkPos(0, 0)));
        var journal = new UndoJournal(maxUnits);
        world.Journal = journal;
        return (world, journal, stone, dirt);
    }

    private static void Place(World world, WorldPos p, ushort id) =>
        world.Journal!.RunUnit(world, "置く", () => world.SetBlock(p, id));

    [Fact]
    public void Redo_ReappliesUndoneUnit_AndCanBeUndoneAgain()
    {
        var (world, journal, stone, _) = Make();
        var p = new WorldPos(1, 10, 1);
        Place(world, p, stone);

        Assert.Equal(UndoStatus.Undone, journal.Undo(world).Status);
        Assert.Equal(1, journal.RedoCount);
        Assert.Equal(UndoStatus.Redone, journal.Redo(world).Status);
        Assert.Equal(stone, world.GetBlock(p));
        Assert.Equal(0, journal.RedoCount);
        Assert.Equal(1, journal.UnitCount);
        Assert.Equal(UndoStatus.Undone, journal.Undo(world).Status);
        Assert.Equal(0, world.GetBlock(p));
    }

    [Fact]
    public void Redo_ReappliesInReverseOrderOfUndo()
    {
        var (world, journal, stone, dirt) = Make();
        var p = new WorldPos(1, 10, 1);
        Place(world, p, stone);
        Place(world, p, dirt);
        journal.Undo(world);
        journal.Undo(world);

        journal.Redo(world);
        Assert.Equal(stone, world.GetBlock(p));
        journal.Redo(world);
        Assert.Equal(dirt, world.GetBlock(p));
        Assert.Equal(UndoStatus.NothingToRedo, journal.Redo(world).Status);
    }

    [Fact]
    public void NewUnit_ClearsRedo_ButEmptyUnitDoesNot()
    {
        var (world, journal, stone, dirt) = Make();
        var p = new WorldPos(1, 10, 1);
        Place(world, p, stone);
        journal.Undo(world);

        journal.RunUnit(world, "何も変えない", () => { });
        Assert.Equal(1, journal.RedoCount);

        Place(world, new WorldPos(2, 10, 2), dirt);
        Assert.Equal(0, journal.RedoCount);
        Assert.Equal(1, journal.TotalCells);
        Assert.Equal(UndoStatus.NothingToRedo, journal.Redo(world).Status);
        Assert.Equal(0, world.GetBlock(p));
    }

    [Fact]
    public void Redo_Blocked_WhenCellChangedAfterUndo_ChangesNothingAndKeepsUnit()
    {
        var (world, journal, stone, dirt) = Make();
        var a = new WorldPos(1, 10, 1);
        var b = new WorldPos(2, 10, 1);
        journal.RunUnit(world, "2 個", () => { world.SetBlock(a, stone); world.SetBlock(b, stone); });
        journal.Undo(world);
        world.SetBlock(b, dirt);

        var outcome = journal.Redo(world);

        Assert.Equal(UndoStatus.Blocked, outcome.Status);
        Assert.Equal(new[] { b }, outcome.Cells);
        Assert.Equal(0, world.GetBlock(a));
        Assert.Equal(dirt, world.GetBlock(b));
        Assert.Equal(1, journal.RedoCount);
    }

    [Fact]
    public void Redo_Blocked_WhenBlockWasMovedIntoCellAfterUndo()
    {
        var (world, journal, stone, _) = Make();
        var a = new WorldPos(1, 10, 1);
        var b = new WorldPos(2, 10, 1);
        var c = new WorldPos(3, 10, 1);
        Place(world, a, stone);
        journal.Undo(world);
        // 取り消し後に別のブロックが a を通って出ていく。値は取り消し直後と同じ空気でも、やり直さない。
        world.SetBlock(b, stone);
        world.MoveBlocks(new[] { (b, a) });
        world.MoveBlocks(new[] { (a, c) });

        Assert.Equal(UndoStatus.Blocked, journal.Redo(world).Status);
        Assert.Equal(0, world.GetBlock(a));
    }

    [Fact]
    public void Redo_RestoresBehaviorStateAtUndoTime()
    {
        var (world, journal, stone, _) = Make();
        var p = new WorldPos(1, 10, 1);
        Place(world, p, stone);
        var chunk = world.GetChunk(p.Chunk)!;
        var state = new BlockBehaviorState("on", 7, false, 3, "text");
        chunk.SetBehaviorState(p.LocalX, p.Y, p.LocalZ, state);

        journal.Undo(world);
        journal.Redo(world);

        Assert.Equal(state, chunk.GetBehaviorState(p.LocalX, p.Y, p.LocalZ));
    }

    [Fact]
    public void ChunkNotLoaded_KeepsUnit_AndSaysSo_ForUndoAndRedo()
    {
        var (world, journal, stone, _) = Make();
        var p = new WorldPos(1, 10, 1);
        Place(world, p, stone);
        var chunk = world.GetChunk(p.Chunk)!;
        world.RemoveChunk(p.Chunk);

        var undo = journal.Undo(world);
        Assert.Equal(UndoStatus.ChunkNotLoaded, undo.Status);
        Assert.Equal("戻せません: 未読み込みのチャンクがあります", undo.Describe(redo: false));
        Assert.Equal(1, journal.UnitCount);

        world.AddChunk(chunk);
        journal.Undo(world);
        world.RemoveChunk(p.Chunk);

        var redo = journal.Redo(world);
        Assert.Equal(UndoStatus.ChunkNotLoaded, redo.Status);
        Assert.Equal("やり直せません: 未読み込みのチャンクがあります", redo.Describe(redo: true));
        Assert.Equal(1, journal.RedoCount);
    }

    [Fact]
    public void Describe_NamesTheDirection()
    {
        var cells = new[] { new WorldPos(0, 0, 0) };
        Assert.Equal("元に戻しました", new UndoOutcome(UndoStatus.Undone, cells).Describe(redo: false));
        Assert.Equal("戻せるものがありません", new UndoOutcome(UndoStatus.NothingToUndo, cells).Describe(redo: false));
        Assert.Equal("やり直しました", new UndoOutcome(UndoStatus.Redone, cells).Describe(redo: true));
        Assert.Equal("やり直せるものがありません", new UndoOutcome(UndoStatus.NothingToRedo, cells).Describe(redo: true));
        Assert.Equal("戻せません: 後から変わったブロックがあります（1 個）", new UndoOutcome(UndoStatus.Blocked, cells).Describe(redo: false));
        Assert.Equal("やり直せません: 後から変わったブロックがあります（1 個）", new UndoOutcome(UndoStatus.Blocked, cells).Describe(redo: true));
    }

    [Fact]
    public void Fill_IsOneUnit_UndoneAndRedoneAtOnce()
    {
        var (world, journal, stone, _) = Make();
        var result = journal.RunUnit(world, "fill", () =>
            FillOperation.Fill(world, new WorldPos(0, 5, 0), new WorldPos(3, 6, 3), FillMode.Replace, stone), out _);
        Assert.Equal(32, result.ChangedCount);
        Assert.Equal(1, journal.UnitCount);

        journal.Undo(world);
        Assert.Equal(0, world.GetBlock(new WorldPos(3, 6, 3)));
        journal.Redo(world);
        Assert.Equal(stone, world.GetBlock(new WorldPos(0, 5, 0)));
        Assert.Equal(stone, world.GetBlock(new WorldPos(3, 6, 3)));
    }

    [Fact]
    public void TemplatePlacement_IsOneUnit()
    {
        var (world, journal, stone, _) = Make();
        var cells = new[] { new StructureCell(0, 0, 0, "test:stone", null), new StructureCell(1, 0, 0, "test:stone", null) };
        Assert.True(StructureTemplate.TryCreate("t", new StructureSize(2, 1, 1), cells, null, out var template, out var error), error);

        journal.RunUnit(world, "構造物を置く", () => StructurePlacer.Place(world, template!, 0, new WorldPos(4, 10, 4)), out _);
        Assert.Equal(1, journal.UnitCount);
        journal.Undo(world);
        Assert.Equal(0, world.GetBlock(new WorldPos(5, 10, 4)));
        journal.Redo(world);
        Assert.Equal(stone, world.GetBlock(new WorldPos(5, 10, 4)));
    }

    [Fact]
    public void RefusedEditTouchingUnloadedChunk_IsNotRecorded()
    {
        var (world, journal, stone, _) = Make();
        var result = journal.RunUnit(world, "fill", () =>
            FillOperation.Fill(world, new WorldPos(14, 5, 0), new WorldPos(17, 5, 0), FillMode.Replace, stone), out var recorded);

        Assert.Equal(FillReason.ChunkNotLoaded, result.Reason);
        Assert.Equal(UndoEndResult.Empty, recorded);
        Assert.Equal(0, journal.UnitCount);
    }

    [Fact]
    public void Saving_KeepsHistory_AndUndoAfterSaveIsSavedAgain()
    {
        var root = Path.Combine(Path.GetTempPath(), "undo-save-" + Guid.NewGuid().ToString("N"));
        try
        {
            var (world, journal, stone, dirt) = Make();
            var a = new WorldPos(1, 10, 1);
            var b = new WorldPos(2, 10, 1);
            Place(world, a, stone);
            Place(world, b, dirt);
            journal.Undo(world);
            var save = new WorldSaveService(root);

            save.SaveChunk(world.GetChunk(a.Chunk)!, world.Registry);

            Assert.Equal(1, journal.UnitCount);
            Assert.Equal(1, journal.RedoCount);
            Assert.False(world.GetChunk(a.Chunk)!.SaveDirty);
            Assert.Equal(UndoStatus.Redone, journal.Redo(world).Status);
            journal.Undo(world);
            journal.Undo(world);
            Assert.True(world.GetChunk(a.Chunk)!.SaveDirty);
            Assert.Equal(0, world.GetBlock(a));
        }
        finally { if (Directory.Exists(root)) Directory.Delete(root, true); }
    }

    [Fact]
    public void DefaultLimit_Is200Units_AndRedoStaysWithinIt()
    {
        var (world, journal, stone, dirt) = Make();
        var p = new WorldPos(1, 10, 1);
        for (int i = 0; i < 205; i++) Place(world, p, i % 2 == 0 ? stone : dirt);
        Assert.Equal(200, journal.UnitCount);
        while (journal.Undo(world).Status == UndoStatus.Undone) { }
        Assert.Equal(200, journal.RedoCount);
        while (journal.Redo(world).Status == UndoStatus.Redone) { }
        Assert.Equal(200, journal.UnitCount);
        Assert.Equal(stone, world.GetBlock(p));
    }

    [Fact]
    public void UndoAndRedo_OfUnbreakableBlockPlacement_Work()
    {
        var (world, journal, _, _) = Make();
        var bedrock = world.Registry.Register(new BlockDefinition("test:bedrock", true, new Color32(0, 0, 0), Unbreakable: true));
        var p = new WorldPos(1, 10, 1);
        Place(world, p, bedrock);

        Assert.Equal(UndoStatus.Undone, journal.Undo(world).Status);
        Assert.Equal(0, world.GetBlock(p));
        journal.Redo(world);
        Assert.Equal(bedrock, world.GetBlock(p));
    }
}
