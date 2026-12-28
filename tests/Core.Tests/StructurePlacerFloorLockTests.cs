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

        // 床の石は変わらないので、成功（Ok）は返せない。
        Assert.NotEqual(PlaceReason.Ok, r.Reason);
        Assert.Equal(0, r.PlacedCount);
        Assert.Equal("base:stone", blocks.Get(w.GetBlock(centre)).Name);
    }
}
