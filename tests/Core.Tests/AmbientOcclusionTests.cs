using SandBox.Core;
using Xunit;

namespace Core.Tests;

/// <summary>
/// 頂点 AO: Level は両側面が塞がれていれば 0、そうでなければ 3 から塞がり数を引いた値（0..3）。
/// Brightness は Curve[level]、Apply は各チャンネルに明るさを掛けて Math.Round(AwayFromZero)。
/// 出典は仕様書 docs/superpowers/specs/2026-12-13-visual-design.md 第 4.a 節（AO_CURVE）。
/// </summary>
public class AmbientOcclusionTests
{
    [Theory]
    [InlineData(false, false, false, 3)]
    [InlineData(true, false, false, 2)]
    [InlineData(false, true, false, 2)]
    [InlineData(false, false, true, 2)]
    [InlineData(true, false, true, 1)]
    [InlineData(false, true, true, 1)]
    [InlineData(true, true, false, 0)]
    [InlineData(true, true, true, 0)]
    public void Level_MapsOcclusionPatternToLevel(bool side1, bool side2, bool corner, int expected)
    {
        Assert.Equal(expected, AmbientOcclusion.Level(side1, side2, corner));
    }

    [Fact]
    public void Brightness_ReturnsCurveValuesForLevels0To3()
    {
        Assert.Equal(0.55, AmbientOcclusion.Brightness(0));
        Assert.Equal(0.72, AmbientOcclusion.Brightness(1));
        Assert.Equal(0.86, AmbientOcclusion.Brightness(2));
        Assert.Equal(1.00, AmbientOcclusion.Brightness(3));
    }

    [Theory]
    [InlineData(-1)]
    [InlineData(4)]
    public void Brightness_ThrowsForOutOfRangeLevel(int level)
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => AmbientOcclusion.Brightness(level));
    }

    [Theory]
    [InlineData(0, 0, 0)]
    [InlineData(200, 100, 50)]
    [InlineData(255, 255, 255)]
    public void Apply_AtLevel3_IsIdentity(byte r, byte g, byte b)
    {
        var c = new Color32(r, g, b);

        Assert.Equal(c, AmbientOcclusion.Apply(c, 3));
    }

    [Fact]
    public void Apply_AtLevel0_DarkensAndRoundsAwayFromZero()
    {
        // 200 * 0.55 = 110, 100 * 0.55 = 55, 50 * 0.55 = 27.5 -> 28
        var result = AmbientOcclusion.Apply(new Color32(200, 100, 50), 0);

        Assert.Equal(new Color32(110, 55, 28), result);
    }

    [Fact]
    public void Apply_AtLevel2_RoundsEachChannel()
    {
        // 1 * 0.86 = 0.86 -> 1, 2 * 0.86 = 1.72 -> 2, 3 * 0.86 = 2.58 -> 3
        var result = AmbientOcclusion.Apply(new Color32(1, 2, 3), 2);

        Assert.Equal(new Color32(1, 2, 3), result);
    }

    [Theory]
    [InlineData(3, 3, 3, 3, true)]
    [InlineData(3, 2, 3, 2, true)]
    [InlineData(2, 3, 2, 3, false)]
    [InlineData(2, 3, 3, 3, false)]
    [InlineData(3, 2, 3, 3, true)]
    [InlineData(0, 3, 3, 3, false)]
    public void UseDefaultSplit_ComparesDiagonalSums(int a0, int a1, int a2, int a3, bool expected)
    {
        Assert.Equal(expected, AmbientOcclusion.UseDefaultSplit(a0, a1, a2, a3));
    }

    [Fact]
    public void UseDefaultSplit_ThrowsWhenArgumentOutOfRange()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => AmbientOcclusion.UseDefaultSplit(0, 0, 0, 4));
    }
}
