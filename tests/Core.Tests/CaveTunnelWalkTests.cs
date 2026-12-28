using SandBox.Core;
using Xunit;

namespace Core.Tests;

/// <summary>
/// 洞窟のトンネル（ウォーク）の判定（docs/superpowers/specs/2026-12-30-cave-tunnels-design.md §2）。
/// 入力はシードと世界座標だけで決まり、半径は 2 セル。
/// </summary>
public class CaveTunnelWalkTests
{
    private static readonly int[] Seeds = { 1, 42, -7 };

    [Fact]
    public void TunnelWalk_IsDeterministic_FromSeedAndCellOnly()
    {
        foreach (var seed in Seeds)
        for (var x = -48; x <= 48; x += 2)
        for (var y = 1; y <= 64; y += 3)
        for (var z = -48; z <= 48; z += 2)
        {
            var first = CaveCarver.TunnelCarved(seed, x, y, z);
            var second = CaveCarver.TunnelCarved(seed, x, y, z);
            Assert.Equal(first, second);
        }

        // 別のシードでは、同じ範囲でも掘る場所が変わる（同じ集合にはならない）。
        var differs = false;
        for (var x = -96; x <= 96 && !differs; x++)
        for (var y = 1; y <= 64 && !differs; y++)
        for (var z = -96; z <= 96 && !differs; z++)
        {
            differs = CaveCarver.TunnelCarved(1, x, y, z) != CaveCarver.TunnelCarved(2, x, y, z);
        }

        Assert.True(differs);
    }

    [Fact]
    public void TunnelWalk_ReachesNoFurtherThan2Cells()
    {
        const int seed = 1;
        var carvedCount = 0;
        for (var x = -64; x <= 64; x++)
        for (var y = 1; y <= 48; y++)
        for (var z = -64; z <= 64; z++)
        {
            if (!CaveCarver.TunnelCarved(seed, x, y, z)) continue;
            carvedCount++;

            // 掘ったセルは、どれかの折れ線（セグメント）から 2 セル以内になければならない。
            var nearest = double.PositiveInfinity;
            foreach (var segment in CaveCarver.TunnelSegmentsNear(seed, x, y, z))
            {
                nearest = Math.Min(nearest, Math.Sqrt(CaveCarver.TunnelDistanceSq(segment, x, y, z)));
            }

            Assert.True(nearest <= 2.0 + 1e-9, $"cell ({x},{y},{z}) is {nearest} cells from its nearest segment");
        }

        // 検査が空振りしないよう、掘られたセルが実際にあることを確かめる。
        Assert.True(carvedCount > 0);
    }
}
