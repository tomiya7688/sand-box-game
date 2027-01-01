using SandBox.Core;
using Xunit;

namespace Core.Tests;

/// <summary>
/// WaterShading（水の深さ・透明度・泡の式）を仕様書
/// docs/superpowers/specs/2026-12-13-visual-design.md 第 4.d 節「水」の式どおりに確かめる。
/// </summary>
public class WaterShadingTests
{
    // 現在の調整値（0.80 / 2.0）。仕様からの変更理由は commit 0d66779。
    [Fact]
    public void Constants_MatchCurrentTuning()
    {
        Assert.Equal(2.0, WaterShading.DepthFalloff);
        Assert.Equal(0.55, WaterShading.AlphaShallow);
        Assert.Equal(0.80, WaterShading.AlphaDeep);
        Assert.Equal(3.0, WaterShading.FresnelPower);
        Assert.Equal(0.6, WaterShading.FresnelMax);
        Assert.Equal(0.125, WaterShading.FoamLineWidth);
        Assert.Equal(0.85, WaterShading.FoamMix);
    }

    [Fact]
    public void DepthFactor_IsZeroAtSurface()
    {
        Assert.Equal(0.0, WaterShading.DepthFactor(0), 9);
    }

    // 1 − exp(−2 × 1) ≒ 0.864665
    [Fact]
    public void DepthFactor_IsAboutEightySixPercentAtFullDepth()
    {
        Assert.Equal(0.864665, WaterShading.DepthFactor(1.0), 6);
    }

    [Fact]
    public void Alpha_IsShallowValueAtSurface()
    {
        Assert.Equal(0.55, WaterShading.Alpha(0), 9);
    }

    // lerp(0.55, 0.80, 0.864665) ≒ 0.766166
    [Fact]
    public void Alpha_AtFullDepthMatchesSpec()
    {
        Assert.Equal(0.766166, WaterShading.Alpha(1.0), 5);
    }

    [Fact]
    public void Alpha_IncreasesMonotonicallyWithDepth()
    {
        double previous = WaterShading.Alpha(0);
        for (double depth = 0.125; depth <= 1.0 + 1e-9; depth += 0.125)
        {
            double current = WaterShading.Alpha(depth);
            Assert.True(current > previous, $"depth={depth} で単調増加しない");
            previous = current;
        }
    }

    // 水の色 = 浅い色 (132,204,196)
    [Fact]
    public void Color_AtSurfaceIsShallowColor()
    {
        var (r, g, b) = WaterShading.Color(0);
        Assert.Equal(132, r, 9);
        Assert.Equal(204, g, 9);
        Assert.Equal(196, b, 9);
    }

    // 深さ 1 は depthFactor 0.864665 での lerp。深い色 (24,80,112) で R ≒ 38.62、G ≒ 96.78、B ≒ 123.37
    // （実装者の brief の記述 36.1 と 129.6 は式と一致しないため、式の値で確かめる）
    [Fact]
    public void Color_AtFullDepthIsLerpedTowardDeepColor()
    {
        var (r, g, b) = WaterShading.Color(1.0);
        Assert.Equal(38.62, r, 1);
        Assert.Equal(96.78, g, 1);
        Assert.Equal(123.37, b, 1);
    }

    [Fact]
    public void Color_DecreasesMonotonicallyInEachChannelWithDepth()
    {
        var previous = WaterShading.Color(0);
        for (double depth = 0.125; depth <= 1.0 + 1e-9; depth += 0.125)
        {
            var current = WaterShading.Color(depth);
            Assert.True(current.R < previous.R, $"R が depth={depth} で減らない");
            Assert.True(current.G < previous.G, $"G が depth={depth} で減らない");
            Assert.True(current.B < previous.B, $"B が depth={depth} で減らない");
            previous = current;
        }
    }

    // #62: 泡は岸の帯ではなく、固体に接する辺から 1/8 ブロック以内の線。式は smoothstep の反転（辺で 1、線の幅で 0）
    [Fact]
    public void FoamLine_IsOneAtSolidEdge()
    {
        Assert.Equal(1.0, WaterShading.FoamLine(0.0), 9);
    }

    [Fact]
    public void FoamLine_IsZeroAtAndBeyondLineWidth()
    {
        Assert.Equal(0.0, WaterShading.FoamLine(WaterShading.FoamLineWidth), 9);
        Assert.Equal(0.0, WaterShading.FoamLine(0.5), 9);
    }

    // 1 − smoothstep(0, 0.125, 0.0625): t = 0.5 で 0.5
    [Fact]
    public void FoamLine_AtHalfWidthIsHalf()
    {
        Assert.Equal(0.5, WaterShading.FoamLine(0.0625), 9);
    }

    [Fact]
    public void FoamLine_IsNonIncreasingWithDistance()
    {
        double previous = WaterShading.FoamLine(0);
        for (double d = 0.005; d <= 0.25 + 1e-9; d += 0.005)
        {
            double current = WaterShading.FoamLine(d);
            Assert.True(current <= previous + 1e-12, $"d={d} で増加している");
            previous = current;
        }
    }

    [Fact]
    public void FoamPulse_ConstantsAreSixTenthsAndFourTenthsAndSumToOne()
    {
        Assert.Equal(0.6, WaterShading.FoamPulseBase);
        Assert.Equal(0.4, WaterShading.FoamPulseAmplitude);
        Assert.Equal(1.0, WaterShading.FoamPulseBase + WaterShading.FoamPulseAmplitude, 12);
    }
}
