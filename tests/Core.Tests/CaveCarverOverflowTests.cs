using SandBox.Core;
using Xunit;

namespace Core.Tests;

/// <summary>
/// 洞窟の密度が int の上端（int.MaxValue）付近で、格子点の座標を折り返さないことを確かめる。
/// 期待値は、同じ三線形補間を long の座標で組み直して求める（実装の関数を使わない）。
/// </summary>
public class CaveCarverOverflowTests
{
    /// <summary>格子点間隔（CaveCarver.SampleSpacing と同じ 4。テストは実装の定数に依存しない値で書く）。</summary>
    private const long Spacing = 4;

    /// <summary>long の座標で、三線形補間の密度を計算する参照実装。</summary>
    private static double ReferenceDensity(long seed, long x, long y, long z)
    {
        var x0 = x - Mod(x, Spacing);
        var y0 = y - Mod(y, Spacing);
        var z0 = z - Mod(z, Spacing);
        var tx = (double)(x - x0) / Spacing;
        var ty = (double)(y - y0) / Spacing;
        var tz = (double)(z - z0) / Spacing;

        double sum = 0;
        for (var dx = 0; dx <= 1; dx++)
        for (var dy = 0; dy <= 1; dy++)
        for (var dz = 0; dz <= 1; dz++)
        {
            var w = (dx == 1 ? tx : 1 - tx) * (dy == 1 ? ty : 1 - ty) * (dz == 1 ? tz : 1 - tz);
            sum += w * CaveCarver.Sample(seed, x0 + dx * Spacing, y0 + dy * Spacing, z0 + dz * Spacing);
        }
        return sum;
    }

    private static long Mod(long a, long b) => ((a % b) + b) % b;

    [Fact]
    public void Density_at_int_max_uses_the_unwrapped_lattice_coordinate()
    {
        const long seed = 0;
        const int x = int.MaxValue;
        const int y = 40;
        const int z = -17;

        var expected = ReferenceDensity(seed, x, y, z);
        var actual = CaveCarver.Density(seed, x, y, z);

        Assert.Equal(expected, actual, 12);
    }

    [Fact]
    public void Density_one_below_int_max_uses_the_unwrapped_lattice_coordinate()
    {
        const long seed = 12345;
        const int x = int.MaxValue - 1;
        const int y = 40;
        const int z = 100;

        var expected = ReferenceDensity(seed, x, y, z);
        var actual = CaveCarver.Density(seed, x, y, z);

        Assert.Equal(expected, actual, 12);
    }

    [Fact]
    public void DensityCache_at_int_max_matches_the_unwrapped_reference()
    {
        const long seed = 0;
        const int x = int.MaxValue;
        const int y = 40;
        const int z = -17;

        var cache = new CaveCarver.DensityCache(seed, x, x, y, y, z, z);
        var expected = ReferenceDensity(seed, x, y, z);

        Assert.Equal(expected, cache.Density(x, y, z), 12);
    }
}
