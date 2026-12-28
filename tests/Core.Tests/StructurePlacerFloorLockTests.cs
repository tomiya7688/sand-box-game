using SandBox.Core;
using Xunit;

namespace Core.Tests;

// Issue #516: 底の保護（y=0 の非空気）が有効なとき、置換可能な石の床へ構造物を置いても成功を返してはいけない。
public class StructurePlacerFloorLockTests
{
    private static readonly WorldPos FloorOrigin = new(4, 0, 4);

    // 箱 (3,2,3)。y=0 の 9 セル（中央 (1,0,1) は階段）。
    private static StructureTemplate Hut(IEnumerable<string>? replaceable = null)
    {
        var cells = new List<StructureCell>();
        for (var i = 0; i < 9; i++)
        {
            int x = i % 3, z = i / 3;
            cells.Add(x == 1 && z == 1
                ? new StructureCell(x, 0, z, "base:stairs", Facing.North)
                : new StructureCell(x, 0, z, "base:stone", null));
        }
        Assert.True(StructureTemplate.TryCreate("hut", new StructureSize(3, 2, 3), cells, replaceable, out var t, out var e), e);
        return t!;
    }

    [Fact]
    public void Place_ReplaceableFloorStone_WithFloorLock_DoesNotReportOkForUnchangedCell()
    {
        var (blocks, behaviors, _) = StructureTestKit.LoadRealMods();
        var (w, _) = StructureTestKit.NewWorld(blocks, behaviors, new[] { (0, 0) });

        // 床（y=0）の中央に置換可能な石を置き、底の保護を有効にする。
        var centre = new WorldPos(5, 0, 5);
        w.SetBlock(centre, blocks.IdOf("base:stone"));
        w.ProtectFloor = true;

        var r = StructurePlacer.Place(w, Hut(new[] { "base:stone" }), 0, FloorOrigin);

        // 床の石は変わらないので、成功（Ok）は返せない。拒否の理由と最初の失敗セルを報告する。
        Assert.Equal(PlaceReason.Blocked, r.Reason);
        Assert.Equal(0, r.PlacedCount);
        Assert.Equal(new WorldPos(5, 0, 5), r.FirstPos);
        Assert.Equal("base:stone", r.BlockName);
        Assert.Equal(1, r.FailedCount);
        Assert.Equal("base:stone", blocks.Get(w.GetBlock(centre)).Name);
    }

    [Fact]
    public void Place_ReplaceableFloorStone_WithoutFloorLock_ReturnsOkAndWritesAllCells()
    {
        var (blocks, behaviors, _) = StructureTestKit.LoadRealMods();
        var (w, _) = StructureTestKit.NewWorld(blocks, behaviors, new[] { (0, 0) });

        // 同じ床・同じ配置。底の保護を無効にすると、置換可能な石の上への配置は成功し、書いたセル数と一致する。
        var centre = new WorldPos(5, 0, 5);
        w.SetBlock(centre, blocks.IdOf("base:stone"));
        w.ProtectFloor = false;

        var template = Hut(new[] { "base:stone" });
        var r = StructurePlacer.Place(w, template, 0, FloorOrigin);

        Assert.Equal(PlaceReason.Ok, r.Reason);
        Assert.Equal(template.Cells.Count, r.PlacedCount);
        Assert.Equal("base:stairs", blocks.Get(w.GetBlock(centre)).Name);
    }

    [Fact]
    public void Place_WithFloorLock_PlacementNotTouchingFloor_ReturnsOk()
    {
        var (blocks, behaviors, _) = StructureTestKit.LoadRealMods();
        var (w, _) = StructureTestKit.NewWorld(blocks, behaviors, new[] { (0, 0) });

        // 床（y=0）に石があり底の保護が有効でも、y=1 だけに置く配置は床に触れないので Ok になる。
        w.SetBlock(new WorldPos(5, 0, 5), blocks.IdOf("base:stone"));
        w.ProtectFloor = true;

        var template = StructureTestKit.Box(1, 1, 1, new StructureCell(0, 0, 0, "base:stone", null));
        var r = StructurePlacer.Place(w, template, 0, new WorldPos(5, 1, 5));

        Assert.Equal(PlaceReason.Ok, r.Reason);
        Assert.Equal(1, r.PlacedCount);
        Assert.Equal("base:stone", blocks.Get(w.GetBlock(new WorldPos(5, 1, 5))).Name);
    }
}
