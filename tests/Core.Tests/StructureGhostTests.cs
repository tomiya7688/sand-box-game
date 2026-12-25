using SandBox.Core;
using Xunit;

namespace Core.Tests;

/// <summary>構造物を置く前の判定（Check）と、ゴースト表示の土台になる回転後の範囲。</summary>
public class StructureGhostTests
{
    private static readonly WorldPos Origin = new(4, 10, 4);

    // 箱 (3,1,3) の石 9 セル。
    private static StructureTemplate Slab(string block = "base:stone")
    {
        var cells = new List<StructureCell>();
        for (var i = 0; i < 9; i++) cells.Add(new StructureCell(i % 3, 0, i / 3, block, null));
        return StructureTestKit.Box(3, 1, 3, cells.ToArray());
    }

    private static (World World, BlockRegistry Blocks) Setup(params (int, int)[] chunks)
    {
        var (blocks, behaviors, _) = StructureTestKit.LoadRealMods();
        var (world, _) = StructureTestKit.NewWorld(blocks, behaviors, chunks.Length == 0 ? new[] { (0, 0) } : chunks);
        return (world, blocks);
    }

    private static bool AnyDirty(World w) => w.LoadedChunks.Any(c => c.SaveDirty || c.MeshDirty);

    private static ushort[] Snapshot(World w, WorldPos origin, int sx, int sy, int sz)
    {
        var list = new List<ushort>();
        for (var x = 0; x < sx; x++)
            for (var y = 0; y < sy; y++)
                for (var z = 0; z < sz; z++)
                    list.Add(w.GetBlock(new WorldPos(origin.X + x, origin.Y + y, origin.Z + z)));
        return list.ToArray();
    }

    [Fact]
    public void Check_FreeSpot_IsOk_AndWritesNothing()
    {
        var (w, _) = Setup();
        var before = Snapshot(w, Origin, 3, 1, 3);
        foreach (var c in w.LoadedChunks) { c.MeshDirty = false; c.SaveDirty = false; }

        var r = StructurePlacer.Check(w, Slab(), 0, Origin);

        Assert.Equal(PlaceReason.Ok, r.Reason);
        Assert.Equal(before, Snapshot(w, Origin, 3, 1, 3));
        Assert.False(AnyDirty(w));
    }

    [Fact]
    public void Check_AgreesWithPlace_WhenPlaceWouldWrite()
    {
        var (w, _) = Setup();
        var checkedResult = StructurePlacer.Check(w, Slab(), 0, Origin);
        var placed = StructurePlacer.Place(w, Slab(), 0, Origin);
        Assert.Equal(checkedResult.Reason, placed.Reason);
        Assert.True(placed.IsOk);
        Assert.Equal(9, placed.PlacedCount);
    }

    [Fact]
    public void Check_Blocked_ReportsSameDetailAsPlace()
    {
        var (w, blocks) = Setup();
        var stone = blocks.IdOf("base:stone");
        w.SetBlock(new WorldPos(6, 10, 5), stone); // (2,0,1)
        w.SetBlock(new WorldPos(5, 10, 4), stone); // (1,0,0)

        var checkedResult = StructurePlacer.Check(w, Slab("base:grass"), 0, Origin);

        Assert.Equal(PlaceReason.Blocked, checkedResult.Reason);
        Assert.Equal(2, checkedResult.FailedCount);
        Assert.Equal(new WorldPos(5, 10, 4), checkedResult.FirstPos);
        Assert.Equal("base:stone", checkedResult.BlockName);
        Assert.Equal(StructurePlacer.Place(w, Slab("base:grass"), 0, Origin), checkedResult);
    }

    [Fact]
    public void Check_Blocked_WritesNothing()
    {
        var (w, blocks) = Setup();
        w.SetBlock(new WorldPos(5, 10, 5), blocks.IdOf("base:stone"));
        var before = Snapshot(w, Origin, 3, 1, 3);
        foreach (var c in w.LoadedChunks) { c.MeshDirty = false; c.SaveDirty = false; }

        Assert.Equal(PlaceReason.Blocked, StructurePlacer.Check(w, Slab(), 0, Origin).Reason);

        Assert.Equal(before, Snapshot(w, Origin, 3, 1, 3));
        Assert.False(AnyDirty(w));
    }

    [Fact]
    public void Check_UnknownBlock_ReportsName()
    {
        var (w, _) = Setup();
        var r = StructurePlacer.Check(w, Slab("base:no_such_block"), 0, Origin);
        Assert.Equal(PlaceReason.UnknownBlock, r.Reason);
        Assert.Equal("base:no_such_block", r.BlockName);
    }

    [Fact]
    public void Check_ChunkNotLoaded_ReportsCell()
    {
        var (w, _) = Setup();
        // x = 14..16 のうち 16 は隣のチャンク（未読込）に入る。
        var r = StructurePlacer.Check(w, Slab(), 0, new WorldPos(14, 10, 4));
        Assert.Equal(PlaceReason.ChunkNotLoaded, r.Reason);
        Assert.NotNull(r.FirstPos);
    }

    [Fact]
    public void Check_OutOfHeight_ReportsCell()
    {
        var (w, _) = Setup();
        var r = StructurePlacer.Check(w, Slab(), 0, new WorldPos(4, Chunk.Height, 4));
        Assert.Equal(PlaceReason.OutOfHeight, r.Reason);
        Assert.Equal(new WorldPos(4, Chunk.Height, 4), r.FirstPos);
    }

    [Fact]
    public void Check_InvalidFacing_IsRefused()
    {
        var (w, _) = Setup();
        var cells = new[] { new StructureCell(0, 0, 0, "base:stairs", (Facing)7) };
        var t = StructureTestKit.Box(1, 1, 1, cells);
        Assert.Equal(PlaceReason.InvalidFacing, StructurePlacer.Check(w, t, 0, Origin).Reason);
    }

    [Fact]
    public void Check_Rotated_UsesRotatedCells()
    {
        var (w, blocks) = Setup();
        // 3x1x1 の横一列。1 回転すると Z 方向の 3 セルになる。
        var row = StructureTestKit.Box(3, 1, 1,
            new StructureCell(0, 0, 0, "base:stone", null),
            new StructureCell(1, 0, 0, "base:stone", null),
            new StructureCell(2, 0, 0, "base:stone", null));
        w.SetBlock(new WorldPos(Origin.X, Origin.Y, Origin.Z + 2), blocks.IdOf("base:stone"));

        Assert.True(StructurePlacer.Check(w, row, 0, Origin).IsOk);

        var turned = StructurePlacer.Check(w, row, 1, Origin);
        Assert.Equal(PlaceReason.Blocked, turned.Reason);
        Assert.Equal(new WorldPos(Origin.X, Origin.Y, Origin.Z + 2), turned.FirstPos);
    }

    [Fact]
    public void RotatedTemplate_StaysInsideRotatedSize()
    {
        var t = StructureTestKit.Box(3, 2, 1,
            new StructureCell(0, 0, 0, "base:stone", null),
            new StructureCell(2, 1, 0, "base:stone", null));
        for (var turns = 0; turns < 4; turns++)
        {
            var r = StructureRotator.Rotate(t, turns);
            foreach (var c in r.Cells)
            {
                Assert.InRange(c.X, 0, r.Size.X - 1);
                Assert.InRange(c.Y, 0, r.Size.Y - 1);
                Assert.InRange(c.Z, 0, r.Size.Z - 1);
            }
        }
    }

    [Fact]
    public void Ghost_UnknownBlocksOnly_BuildsNothing()
    {
        var (_, blocks) = Setup();
        var t = StructureTestKit.Box(1, 1, 1, new StructureCell(0, 0, 0, "base:no_such_block", null));
        Assert.Empty(StructureGhost.Build(t, 0, blocks));
    }

    [Fact]
    public void Ghost_Rotation_MovesTheShapeAlongZ()
    {
        var (_, blocks) = Setup();
        var row = StructureTestKit.Box(3, 1, 1,
            new StructureCell(0, 0, 0, "base:stone", null),
            new StructureCell(1, 0, 0, "base:stone", null),
            new StructureCell(2, 0, 0, "base:stone", null));

        var flat = StructureGhost.Build(row, 0, blocks).SelectMany(m => m.Vertices).ToList();
        Assert.True(flat.Count > 0);
        Assert.InRange(flat.Max(v => v.X), 0f, 3.01f);
        Assert.InRange(flat.Max(v => v.Z), 0f, 1.01f);

        var turned = StructureGhost.Build(row, 1, blocks).SelectMany(m => m.Vertices).ToList();
        Assert.InRange(turned.Max(v => v.X), 0f, 1.01f);
        Assert.InRange(turned.Max(v => v.Z), 2.99f, 3.01f);
    }
}
