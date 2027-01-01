using SandBox.Core;
using Xunit;

namespace Core.Tests;

// Issue #127: 材料の行は「範囲に入っているもの」を数える。取り込み（保存）と同じ中身になることを固定する。
// 置くときは何も消費しない（材料は範囲の取り込みにだけ使う）ので、置き換え可能なブロックも数に入れて食い違わない。
public class Issue127MaterialCountMatchesCaptureTests
{
    [Fact]
    public void MaterialTotal_MatchesCapturedCellCount_IncludingReplaceableLikeWater()
    {
        var (blocks, behaviors, _) = StructureTestKit.LoadRealMods();
        var (world, _) = StructureTestKit.NewWorld(blocks, behaviors, (0, 0));
        var stone = blocks.IdOf("base:stone");
        var water = blocks.IdOf("base:water");
        world.SetBlock(new WorldPos(0, 0, 0), stone);
        world.SetBlock(new WorldPos(1, 0, 0), water);
        world.SetBlock(new WorldPos(2, 0, 0), water);

        var a = new WorldPos(0, 0, 0);
        var b = new WorldPos(2, 1, 0);
        var count = MaterialCount.Count(world, a, b);
        var capture = StructureCapture.Capture(world, a, b, "x");

        Assert.Equal(MaterialReason.Ok, count.Reason);
        Assert.Equal(CaptureReason.Ok, capture.Reason);
        Assert.Equal(capture.Template!.Cells.Count, count.Total);
        Assert.Equal(3, count.Total);
        Assert.Equal(new[] { ("base:water", 2), ("base:stone", 1) },
            count.Entries.Select(e => (e.Block, e.Count)).ToArray());
    }
}
