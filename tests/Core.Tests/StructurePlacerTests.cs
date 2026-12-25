using SandBox.Core;
using Xunit;

namespace Core.Tests;

public class StructurePlacerTests
{
    private static readonly WorldPos Origin = new(4, 10, 4);
    private static readonly WorldPos BoundaryOrigin = new(14, 10, 4);

    // 箱 (3,2,3)。石 8 セル + 階段 1 セル（North）。階段は (1,0,1)。
    private static StructureTemplate Hut(string stairsBlock = "base:stairs", string stone = "base:stone",
        IEnumerable<string>? replaceable = null)
    {
        var cells = new List<StructureCell>();
        for (var i = 0; i < 9; i++)
        {
            int x = i % 3, z = i / 3;
            cells.Add(x == 1 && z == 1
                ? new StructureCell(x, 0, z, stairsBlock, Facing.North)
                : new StructureCell(x, 0, z, stone, null));
        }
        Assert.True(StructureTemplate.TryCreate("hut", new StructureSize(3, 2, 3), cells, replaceable, out var t, out var e), e);
        return t!;
    }

    private static (World World, BlockRegistry Blocks, ActiveBehaviorSet Active) Setup(params (int, int)[] chunks)
    {
        var (blocks, behaviors, _) = StructureTestKit.LoadRealMods();
        var (world, active) = StructureTestKit.NewWorld(blocks, behaviors, chunks.Length == 0 ? new[] { (0, 0) } : chunks);
        return (world, blocks, active);
    }

    private static WorldPos At(WorldPos o, StructureCell c) => new(o.X + c.X, o.Y + c.Y, o.Z + c.Z);

    private static bool AnyDirty(World w) => w.LoadedChunks.Any(c => c.SaveDirty || c.MeshDirty);

    [Fact]
    public void Place_WritesAllCellsAtOrigin()
    {
        var (w, blocks, _) = Setup();
        var t = Hut();
        var r = StructurePlacer.Place(w, t, 0, Origin);
        Assert.True(r.IsOk);
        foreach (var c in t.Cells)
            Assert.Equal(c.Block, blocks.Get(w.GetBlock(At(Origin, c))).Name);
    }

    [Fact]
    public void Place_ReturnsPlacedCount()
    {
        var (w, _, _) = Setup();
        Assert.Equal(9, StructurePlacer.Place(w, Hut(), 0, Origin).PlacedCount);
    }

    [Fact]
    public void Place_RefusesWhenCellBlocked_WritesNothing()
    {
        var (w, blocks, _) = Setup();
        var centre = new WorldPos(5, 10, 5);
        w.SetBlock(centre, blocks.IdOf("base:stone"));
        foreach (var c in w.LoadedChunks) { c.MeshDirty = false; c.SaveDirty = false; }

        var r = StructurePlacer.Place(w, Hut(), 0, Origin);

        Assert.Equal(PlaceReason.Blocked, r.Reason);
        foreach (var c in Hut().Cells)
        {
            var p = At(Origin, c);
            if (p != centre) Assert.Equal((ushort)0, w.GetBlock(p));
        }
        Assert.False(AnyDirty(w));
    }

    [Fact]
    public void Place_BlockedDetail_ReportsFirstCellAndCount()
    {
        var (w, blocks, _) = Setup();
        var stone = blocks.IdOf("base:stone");
        w.SetBlock(new WorldPos(6, 10, 5), stone); // (2,0,1)
        w.SetBlock(new WorldPos(5, 10, 4), stone); // (1,0,0): Z が小さいので先
        var r = StructurePlacer.Place(w, Hut(), 0, Origin);
        Assert.Equal(PlaceReason.Blocked, r.Reason);
        Assert.Equal(2, r.FailedCount);
        Assert.Equal(new WorldPos(5, 10, 4), r.FirstPos);
        Assert.Equal("base:stone", r.BlockName);
    }

    [Fact]
    public void Place_ReplaceableStoneAllowsPlacement()
    {
        var (w, blocks, _) = Setup();
        w.SetBlock(new WorldPos(5, 10, 5), blocks.IdOf("base:stone"));
        var r = StructurePlacer.Place(w, Hut(replaceable: new[] { "base:stone" }), 0, Origin);
        Assert.True(r.IsOk);
        Assert.Equal("base:stairs", blocks.Get(w.GetBlock(new WorldPos(5, 10, 5))).Name);
        Assert.Equal("base:stone", blocks.Get(w.GetBlock(new WorldPos(4, 10, 4))).Name);
    }

    [Fact]
    public void Place_ReplaceableDoesNotAllowOtherBlocks()
    {
        var (w, blocks, _) = Setup();
        w.SetBlock(new WorldPos(5, 10, 5), blocks.IdOf("base:grass"));
        var r = StructurePlacer.Place(w, Hut(replaceable: new[] { "base:stone" }), 0, Origin);
        Assert.Equal(PlaceReason.Blocked, r.Reason);
        Assert.Equal("base:grass", r.BlockName);
    }

    [Fact]
    public void Place_RefusesBelowYZero()
    {
        var (w, _, _) = Setup();
        var r = StructurePlacer.Place(w, Hut(), 0, new WorldPos(4, -1, 4));
        Assert.Equal(PlaceReason.OutOfHeight, r.Reason);
        Assert.False(AnyDirty(w));
        Assert.Equal((ushort)0, w.GetBlock(new WorldPos(4, 0, 4)));
    }

    [Fact]
    public void Place_RefusesAboveTop()
    {
        var (w, _, _) = Setup();
        var t = StructureTestKit.Box(1, 2, 1, new StructureCell(0, 0, 0, "base:stone", null), new StructureCell(0, 1, 0, "base:stone", null));
        var r = StructurePlacer.Place(w, t, 0, new WorldPos(4, Chunk.Height - 1, 4));
        Assert.Equal(PlaceReason.OutOfHeight, r.Reason);
        Assert.Equal((ushort)0, w.GetBlock(new WorldPos(4, Chunk.Height - 1, 4)));
        Assert.False(AnyDirty(w));
    }

    [Fact]
    public void Place_RefusesWhenOnlyTopCellAboveHeight()
    {
        var (w, _, _) = Setup();
        // 高さ 7。起点 Y=250 なので、Y=250..255 の 6 段は範囲内、最上段の Y=256 だけが範囲外。
        var cells = Enumerable.Range(0, 7).Select(y => new StructureCell(0, y, 0, "base:stone", null)).ToArray();
        var t = StructureTestKit.Box(1, 7, 1, cells);
        var r = StructurePlacer.Place(w, t, 0, new WorldPos(4, 250, 4));
        Assert.Equal(PlaceReason.OutOfHeight, r.Reason);
        Assert.Equal(0, r.PlacedCount);
        Assert.Equal(1, r.FailedCount);
        for (var y = 250; y < Chunk.Height; y++)
            Assert.Equal((ushort)0, w.GetBlock(new WorldPos(4, y, 4)));
        Assert.False(AnyDirty(w));
    }

    [Fact]
    public void Place_RefusesUnloadedChunk_WritesNothing()
    {
        var (w, _, _) = Setup((0, 0));
        var r = StructurePlacer.Place(w, Hut(), 0, BoundaryOrigin);
        Assert.Equal(PlaceReason.ChunkNotLoaded, r.Reason);
        Assert.Equal((ushort)0, w.GetBlock(new WorldPos(14, 10, 4)));
        Assert.Equal((ushort)0, w.GetBlock(new WorldPos(15, 10, 5)));
        Assert.False(w.GetChunk(new ChunkPos(0, 0))!.SaveDirty);
        Assert.False(AnyDirty(w));
    }

    [Fact]
    public void Place_RefusesUnknownBlockName()
    {
        var (w, _, _) = Setup();
        var r = StructurePlacer.Place(w, Hut(stairsBlock: "base:nope"), 0, Origin);
        Assert.Equal(PlaceReason.UnknownBlock, r.Reason);
        Assert.Equal("base:nope", r.BlockName);
        Assert.Equal((ushort)0, w.GetBlock(new WorldPos(4, 10, 4)));
        Assert.False(AnyDirty(w));
    }

    [Fact]
    public void Place_InvalidFacingInLaterCell_WritesNothing()
    {
        var (w, _, _) = Setup();
        // 1 つ目は正しい石、2 つ目の階段の向きだけ範囲外 (4)。拒否されて、1 つ目も書かれないこと。
        var t = StructureTestKit.Box(2, 1, 1,
            new StructureCell(0, 0, 0, "base:stone", null),
            new StructureCell(1, 0, 0, "base:stairs", (Facing)4));

        var r = StructurePlacer.Place(w, t, 0, Origin);

        Assert.False(r.IsOk);
        Assert.Equal((ushort)0, w.GetBlock(Origin));
        Assert.Equal((ushort)0, w.GetBlock(new WorldPos(Origin.X + 1, Origin.Y, Origin.Z)));
        Assert.False(AnyDirty(w));
    }

    [Fact]
    public void Place_RotatedInvalidFacing_RefusedBeforeNormalization_WritesNothing()
    {
        var (w, _, _) = Setup();
        // 元テンプレートの向き 4 は範囲外。回転すると TurnOnce が (4+1)%4=1 に直してしまうので、
        // 回転の前の値で検査して拒否されること（何も書かないこと）。
        var t = StructureTestKit.Box(2, 1, 1,
            new StructureCell(0, 0, 0, "base:stone", null),
            new StructureCell(1, 0, 0, "base:stairs", (Facing)4));

        var r = StructurePlacer.Place(w, t, 1, Origin);

        Assert.False(r.IsOk);
        Assert.Equal(PlaceReason.InvalidFacing, r.Reason);
        Assert.Equal(0, r.PlacedCount);
        for (var dz = 0; dz < 2; dz++)
            Assert.Equal((ushort)0, w.GetBlock(new WorldPos(Origin.X, Origin.Y, Origin.Z + dz)));
        Assert.False(AnyDirty(w));
    }

    [Fact]
    public void Place_RefusalOrder_HeightBeforeChunkBeforeBlocked()
    {
        // 高さ範囲外のセルと石に当たるセルが同居: 2 段の箱を Chunk.Height - 2 に置くと上の段が範囲外
        var (w, blocks, _) = Setup();
        var t = StructureTestKit.Box(1, 3, 1,
            new StructureCell(0, 0, 0, "base:stone", null), new StructureCell(0, 2, 0, "base:stone", null));
        var top = new WorldPos(4, Chunk.Height - 2, 4);
        w.SetBlock(top, blocks.IdOf("base:stone"));
        Assert.Equal(PlaceReason.OutOfHeight, StructurePlacer.Place(w, t, 0, top).Reason);

        // 未読込のセルと石に当たるセルが同居
        var (w2, blocks2, _) = Setup((0, 0));
        w2.SetBlock(new WorldPos(14, 10, 4), blocks2.IdOf("base:stone"));
        Assert.Equal(PlaceReason.ChunkNotLoaded, StructurePlacer.Place(w2, Hut(), 0, BoundaryOrigin).Reason);
    }

    [Fact]
    public void Place_StraddlesChunkBoundary_MarksAllChunksDirty()
    {
        var (w, _, _) = Setup((0, 0), (1, 0));
        Assert.True(StructurePlacer.Place(w, Hut(), 0, BoundaryOrigin).IsOk);
        foreach (var cp in new[] { new ChunkPos(0, 0), new ChunkPos(1, 0) })
        {
            Assert.True(w.GetChunk(cp)!.SaveDirty);
            Assert.True(w.GetChunk(cp)!.MeshDirty);
        }
    }

    [Fact]
    public void Place_StraddlesChunkBoundaryAlongZ()
    {
        // 隣の chunk (0,-1) は z=-16..-1。起点 z=-1 の箱 (z=-1..1) は、負側の chunk と z=0 の chunk の両方にまたがる。
        var (w, blocks, _) = Setup((0, 0), (0, -1));
        var negOrigin = new WorldPos(4, 10, -1);
        Assert.True(StructurePlacer.Place(w, Hut(), 0, negOrigin).IsOk);
        Assert.Equal("base:stone", blocks.Get(w.GetBlock(new WorldPos(4, 10, -1))).Name);
        Assert.Equal("base:stone", blocks.Get(w.GetBlock(new WorldPos(4, 10, 0))).Name);
        foreach (var cp in new[] { new ChunkPos(0, 0), new ChunkPos(0, -1) })
        {
            Assert.True(w.GetChunk(cp)!.SaveDirty);
            Assert.True(w.GetChunk(cp)!.MeshDirty);
        }
    }

    [Fact]
    public void Place_TopCellAtExactHeight255_Succeeds()
    {
        var (w, _, _) = Setup();
        // 高さ 2。起点 Y=254 なので、Y=254 と最上段の Y=255 がちょうど範囲内（Chunk.Height - 1）。
        var t = StructureTestKit.Box(1, 2, 1, new StructureCell(0, 0, 0, "base:stone", null), new StructureCell(0, 1, 0, "base:stone", null));
        var r = StructurePlacer.Place(w, t, 0, new WorldPos(4, Chunk.Height - 2, 4));
        Assert.True(r.IsOk);
        Assert.Equal(PlaceReason.Ok, r.Reason);
        Assert.NotEqual((ushort)0, w.GetBlock(new WorldPos(4, Chunk.Height - 1, 4)));
    }

    [Fact]
    public void Place_AtBoundary_MarksNeighbourChunkMeshDirty()
    {
        var (w, _, _) = Setup((0, 0), (-1, 0));
        Assert.True(StructurePlacer.Place(w, Hut(), 0, new WorldPos(0, 10, 4)).IsOk);
        var n = w.GetChunk(new ChunkPos(-1, 0))!;
        Assert.True(n.MeshDirty);
        Assert.False(n.SaveDirty);
    }

    [Fact]
    public void Place_Rotated_WritesRotatedCellsAndFacing()
    {
        var (w, blocks, _) = Setup();
        var t = Hut();
        var rotated = StructureRotator.Rotate(t, 1);
        Assert.True(StructurePlacer.Place(w, t, 1, Origin).IsOk);
        foreach (var c in rotated.Cells)
        {
            var p = At(Origin, c);
            Assert.Equal(c.Block, blocks.Get(w.GetBlock(p)).Name);
            Assert.Equal(c.Facing, w.GetFacing(p));
        }
        Assert.Equal(Facing.East, w.GetFacing(new WorldPos(5, 10, 5)));
    }

    [Fact]
    public void Place_FacingSurvivesChunkSerializerRoundTrip()
    {
        var (w, blocks, _) = Setup();
        Assert.True(StructurePlacer.Place(w, Hut(), 1, Origin).IsOk);
        var ser = new ChunkSerializer();
        var bytes = ser.Serialize(w.GetChunk(new ChunkPos(0, 0))!, blocks);
        var result = ser.Deserialize(bytes, new ChunkPos(0, 0), blocks);
        Assert.False(result.Corrupt);
        var w2 = new World(blocks);
        w2.AddChunk(result.Chunk!);
        Assert.Equal(Facing.East, w2.GetFacing(new WorldPos(5, 10, 5)));
    }

    [Fact]
    public void Place_NonFacingBlock_StoresNoFacing()
    {
        var (w, _, _) = Setup();
        Assert.True(StructurePlacer.Place(w, Hut(), 0, Origin).IsOk);
        Assert.Null(w.GetFacing(new WorldPos(4, 10, 4)));
        var (w2, _, _) = Setup();
        Assert.True(StructurePlacer.Place(w2, Hut(), 1, Origin).IsOk);
        Assert.Null(w2.GetFacing(new WorldPos(4, 10, 4)));
    }

    [Fact]
    public void Place_BehaviorBlock_RegistersInitialState()
    {
        var (w, blocks, active) = Setup();
        var t = StructureTestKit.Box(1, 1, 1, new StructureCell(0, 0, 0, "base:lever", null));
        Assert.True(StructurePlacer.Place(w, t, 0, Origin).IsOk);
        Assert.True(active.Contains(Origin));
        var (_, behaviors, _) = StructureTestKit.LoadRealMods();
        var initial = behaviors.Get(blocks.Get(blocks.IdOf("base:lever")).Behavior!).Initial;
        Assert.Equal(initial, w.GetChunk(new ChunkPos(0, 0))!.GetBehaviorState(Origin.LocalX, Origin.Y, Origin.LocalZ)!.Value.CurrentState);
    }

    // 座標の加算が int を溢れる origin は、折り返して別の場所に書かず TooLarge で拒否される（#74）。
    [Theory]
    [InlineData(int.MaxValue - 1, 10, 4)]
    [InlineData(4, 10, int.MaxValue - 1)]
    public void Place_OffsetOverflowingInt_IsTooLarge_WritesNothing(int x, int y, int z)
    {
        var (w, _, _) = Setup();
        var origin = new WorldPos(x, y, z);

        Assert.Equal(PlaceReason.TooLarge, StructurePlacer.Check(w, Hut(), 0, origin).Reason);

        var r = StructurePlacer.Place(w, Hut(), 0, origin);
        Assert.Equal(PlaceReason.TooLarge, r.Reason);
        Assert.Equal(0, r.PlacedCount);
        Assert.False(AnyDirty(w));
    }

    [Fact]
    public void PlaceResult_Describe_BlockedMentionsPositionAndBlock()
    {
        var text = new PlaceResult(PlaceReason.Blocked, 0, new WorldPos(10, 9, 11), "base:stone", 1).Describe();
        Assert.Contains("(10, 9, 11)", text);
        Assert.Contains("base:stone", text);
    }
}
