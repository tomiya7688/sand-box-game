using SandBox.Core;
using Xunit;

namespace Core.Tests;

/// <summary>
/// FogMath.Factor = 1 - exp(-距離 × 密度)。値の出典は仕様書第 4.b 節「霧」の予測値
/// （docs/superpowers/specs/2026-12-13-visual-design.md）。
/// </summary>
public class FogMathTests
{
    private const double SpecDensity = 0.012; // 第 4.b 節 FogDensity

    [Fact]
    public void Factor_AtZeroDistance_IsZero()
    {
        Assert.Equal(0.0, FogMath.Factor(0, SpecDensity), 10);
    }

    // 第 4.b 節の予測値: 32 で約 32%、64 で約 54%、100 で約 70%、200 で約 91%
    [Theory]
    [InlineData(32, 0.319)]
    [InlineData(64, 0.536)]
    [InlineData(100, 0.699)]
    [InlineData(200, 0.909)]
    public void Factor_MatchesSpecPredictions(double distance, double expected)
    {
        Assert.InRange(FogMath.Factor(distance, SpecDensity), expected - 0.001, expected + 0.001);
    }

    [Fact]
    public void Factor_IsMonotonicallyIncreasing()
    {
        double previous = FogMath.Factor(0, SpecDensity);
        for (int d = 1; d <= 400; d++)
        {
            double current = FogMath.Factor(d, SpecDensity);
            Assert.True(current > previous, $"distance {d} で単調増加しない");
            previous = current;
        }
    }

    [Fact]
    public void Factor_AtVeryLargeDistance_ApproachesOne()
    {
        Assert.True(FogMath.Factor(10000, SpecDensity) > 0.999);
    }

    [Fact]
    public void Factor_NegativeDistance_IsZero()
    {
        Assert.Equal(0.0, FogMath.Factor(-5, SpecDensity), 10);
    }
}
