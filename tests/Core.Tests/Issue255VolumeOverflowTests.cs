using SandBox.Core;
using Xunit;

namespace Core.Tests;

// Issue #255: 材料リストの体積を long で掛けると、角の座標が大きいときに溢れて負になり、上限の検査を通り抜けていた。
public class Issue255VolumeOverflowTests
{
    private static (World World, BlockRegistry Blocks) Setup()
    {
        var (blocks, behaviors, _) = StructureTestKit.LoadRealMods();
        var (world, _) = StructureTestKit.NewWorld(blocks, behaviors, (0, 0));
        return (world, blocks);
    }

    [Fact]
    public void Count_VolumeThatOverflowsLong_IsTooLargeNotChunkNotLoaded()
    {
        // 各辺が約 4e9 で、体積の積は約 1.6e19（long の上限 9.2e18 を超える）。
        // 溢れて負になると上限の検査を通り、後段の「チャンクが読み込まれていません」に進んでしまう。
        var (w, _) = Setup();

        var r = MaterialCount.Count(w,
            new WorldPos(-2_000_000_000, 0, -2_000_000_000),
            new WorldPos(2_000_000_000, 0, 2_000_000_000));

        Assert.Equal(MaterialReason.TooLarge, r.Reason);
        Assert.Equal(0, r.Total);
    }

    [Fact]
    public void Count_VolumeJustOverLimit_StillTooLarge()
    {
        // 体積の検査そのものは変わらないことを確かめる（32769 セル = 32769 × 1 × 1）。
        var (w, _) = Setup();

        var r = MaterialCount.Count(w, new WorldPos(0, 5, 0), new WorldPos(FillLimits.MaxVolume, 5, 0));

        Assert.Equal(MaterialReason.TooLarge, r.Reason);
    }
}
