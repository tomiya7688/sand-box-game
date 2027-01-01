using SandBox.Core;
using Xunit;

namespace Core.Tests;

// #74: (1) 整数の溢れは TooLarge ではなく専用の Overflow で返す。(2) 寸法（高さ・座標の範囲）の超過は体積の超過より先に判定する。
public class Issue74ReasonAndOrderTests
{
    private static (World World, ushort Stone) Setup()
    {
        var (blocks, behaviors, _) = StructureTestKit.LoadRealMods();
        var (world, _) = StructureTestKit.NewWorld(blocks, behaviors, (0, 0));
        return (world, blocks.TryIdOf("base:stone", out var id) ? id : throw new InvalidOperationException());
    }

    // (1) 座標の加算が int を溢れる origin は、専用の Overflow で拒否される（何も書かない）。
    [Theory]
    [InlineData(int.MaxValue - 1, 10, 4)]
    [InlineData(4, 10, int.MaxValue - 1)]
    public void Place_OffsetOverflowingInt_ReturnsOverflowReason(int x, int y, int z)
    {
        var (world, _) = Setup();
        // セルを 2 の位置に置き、origin の加算（+2）が int を溢れるようにする。
        var hut = StructureTestKit.Box(3, 3, 3, new StructureCell(2, 2, 2, "base:stone", null));
        var origin = new WorldPos(x, y, z);

        Assert.Equal(PlaceReason.Overflow, StructurePlacer.Check(world, hut, 0, origin).Reason);

        var r = StructurePlacer.Place(world, hut, 0, origin);
        Assert.Equal(PlaceReason.Overflow, r.Reason);
        Assert.Equal(0, r.PlacedCount);
    }

    // (2) 体積を超えていても、高さの外なら寸法の理由（OutOfHeight）を返す。体積の理由（TooLarge）は返さない。
    [Fact]
    public void MaterialCount_OutOfHeightAndOverVolume_ReportsOutOfHeightFirst()
    {
        var (world, _) = Setup();
        // 32 × 17 × 65 = 35360 セル（上限超え）。minY = -1 は高さの外。
        var r = MaterialCount.Count(world, new WorldPos(0, -1, 0), new WorldPos(31, 15, 64));
        Assert.Equal(MaterialReason.OutOfHeight, r.Reason);
    }

    [Fact]
    public void Fill_OutOfHeightAndOverVolume_ReportsOutOfHeightFirst()
    {
        var (world, stone) = Setup();
        // 32 × 17 × 65 = 35360 セル（上限超え）。minY = -1 は高さの外。
        var r = FillOperation.Fill(world, new WorldPos(0, -1, 0), new WorldPos(31, 15, 64), FillMode.Replace, stone);
        Assert.Equal(FillReason.OutOfHeight, r.Reason);
        Assert.Equal(0, r.ChangedCount);
    }
}
