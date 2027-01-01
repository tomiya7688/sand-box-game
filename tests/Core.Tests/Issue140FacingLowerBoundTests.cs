using SandBox.Core;
using Xunit;

namespace Core.Tests;

// Issue #140: 向きの範囲外の値が TryCreate を通らないことを固定する回帰テスト。
// Facing は byte 基底なので負の値は作れず、(Facing)(-1) は実行時に 255 になって上限検査で拒否される（既に直っている）。
public class Issue140FacingLowerBoundTests
{
    [Fact]
    public void NegativeFacingCast_IsStoredAsByte_AndRejectedByUpperBound()
    {
        // 定数の (Facing)(-1) は byte 基底のためコンパイルできないので、実行時に作る。
        var minusOne = -1;
        var facing = (Facing)minusOne;
        Assert.Equal(255, (int)facing);

        var cells = new[] { new StructureCell(0, 0, 0, "base:stairs", facing) };
        var ok = StructureTemplate.TryCreate(null, new StructureSize(1, 1, 1), cells, null, out var t, out var error);

        Assert.False(ok);
        Assert.Null(t);
        Assert.Contains("向き", error);
    }

    [Fact]
    public void TryCreate_RejectsFacingAboveWest()
    {
        var cells = new[] { new StructureCell(0, 0, 0, "base:stairs", (Facing)4) };

        var ok = StructureTemplate.TryCreate(null, new StructureSize(1, 1, 1), cells, null, out _, out var error);

        Assert.False(ok);
        Assert.Contains("向き", error);
    }

    [Fact]
    public void TryCreate_AcceptsEveryValidFacing()
    {
        foreach (var f in new[] { Facing.North, Facing.East, Facing.South, Facing.West })
        {
            var cells = new[] { new StructureCell(0, 0, 0, "base:stairs", f) };
            Assert.True(StructureTemplate.TryCreate(null, new StructureSize(1, 1, 1), cells, null, out _, out var error), error);
        }
    }
}
