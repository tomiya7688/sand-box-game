using SandBox.Core;
using Xunit;

namespace Core.Tests;

// Issue #516: ProtectFloor が有効なとき、保護された床の石を覆う構造物の配置は Ok と返してはいけない。
// 床のブロックは変わらないので、拒否（Blocked）と最初の失敗セルを返す。
public class ProtectFloorPlacementTests
{
    [Fact]
    public void ProtectFloorOn_StructureCoveringProtectedFloorStone_IsRefusedAndFloorUnchanged()
    {
        var (blocks, behaviors, _) = StructureTestKit.LoadRealMods();
        var (w, _) = StructureTestKit.NewWorld(blocks, behaviors, new[] { (0, 0) });

        // 床（y=0）に石を置き、底の保護を有効にする。石は置換可能としても、保護により書けない。
        var floorCell = new WorldPos(5, 0, 5);
        w.SetBlock(floorCell, blocks.IdOf("base:stone"));
        w.ProtectFloor = true;

        // 床の (5,0,5) を覆う 1x1x1 の構造物（置換可能な石を含む）。
        Assert.True(StructureTemplate.TryCreate("cover", new StructureSize(1, 1, 1),
            new[] { new StructureCell(0, 0, 0, "base:stone", null) }, new[] { "base:stone" }, out var t, out var e), e);

        var r = StructurePlacer.Place(w, t!, 0, floorCell);

        Assert.NotEqual(PlaceReason.Ok, r.Reason);
        Assert.Equal(PlaceReason.Blocked, r.Reason);
        Assert.Equal(0, r.PlacedCount);
        Assert.Equal(floorCell, r.FirstPos);
        Assert.Equal("base:stone", blocks.Get(w.GetBlock(floorCell)).Name);
        Assert.False(r.IsOk);
        Assert.Contains("置けません", r.Describe());
    }

    [Fact]
    public void ProtectFloorOn_CheckAgreesWithPlace_ForCoveredProtectedFloorStone()
    {
        var (blocks, behaviors, _) = StructureTestKit.LoadRealMods();
        var (w, _) = StructureTestKit.NewWorld(blocks, behaviors, new[] { (0, 0) });

        var floorCell = new WorldPos(5, 0, 5);
        w.SetBlock(floorCell, blocks.IdOf("base:stone"));
        w.ProtectFloor = true;

        Assert.True(StructureTemplate.TryCreate("cover", new StructureSize(1, 1, 1),
            new[] { new StructureCell(0, 0, 0, "base:stone", null) }, new[] { "base:stone" }, out var t, out var e), e);

        // Check と Place は同じ判定を通るので、Check が Ok を返す配置を Place が拒否することはない。
        var check = StructurePlacer.Check(w, t!, 0, floorCell);
        Assert.Equal(PlaceReason.Blocked, check.Reason);
        Assert.Equal(blocks.IdOf("base:stone"), w.GetBlock(floorCell));
    }
}
