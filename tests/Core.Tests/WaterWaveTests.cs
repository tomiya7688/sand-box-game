using SandBox.Core;
using Xunit;

namespace Core.Tests;

/// <summary>
/// WaterWave（水の波の式）と WaterParams（既定の波の定数）の検査。
/// 値の出典は docs/superpowers/plans/2026-12-15-visual-phase4-water.md の Task 2。
/// </summary>
public class WaterWaveTests
{
    private static WaterParams SingleWave(int index, double amplitude)
    {
        var amplitudes = new double[] { 0, 0, 0 };
        amplitudes[index] = amplitude;
        var p = WaterParams.Default;
        return new WaterParams(amplitudes, p.Directions.ToArray(), p.Wavelengths.ToArray(), p.Speeds.ToArray(), p.Phases.ToArray());
    }

    private static void AssertClose(double expected, double actual, double tolerance)
    {
        Assert.True(Math.Abs(actual - expected) <= tolerance, $"expected {expected} ± {tolerance}, actual {actual}");
    }

    [Fact]
    public void Height_AtOrigin_TimeZero_MatchesHandComputedValue()
    {
        // 0.0375 * sin(1.7) + 0.018 * sin(4.1)（#48 の新振幅）≒ 0.0224584（python3 で再計算: 0.022458442392808187）
        AssertClose(0.0224584, WaterWave.Height(0, 0, 0, WaterParams.Default), 1e-6);
    }

    [Fact]
    public void Height_AtNonOriginPoint_MatchesGoldenValue()
    {
        // 原点では sin(0)=0 で方向の取り違えを見抜けないので、原点以外の点も固定する。
        // python3 で再計算した値（#48 の新振幅）: -0.05395724820109217
        AssertClose(-0.0539572, WaterWave.Height(3.2, -1.4, 2.0, WaterParams.Default), 1e-6);
    }

    [Fact]
    public void Constructor_CopiesInputArrays()
    {
        var amplitudes = new double[] { 0.040, 0.025, 0.012 };
        var directions = new (double X, double Z)[] { (1.0, 0.3), (-0.6, 1.0), (0.2, -1.0) };
        var wavelengths = new double[] { 6.0, 3.1, 1.7 };
        var speeds = new double[] { 0.8, 1.1, 1.5 };
        var phases = new double[] { 0.0, 1.7, 4.1 };
        var p = new WaterParams(amplitudes, directions, wavelengths, speeds, phases);
        double before = WaterWave.Height(3.2, -1.4, 2.0, p);

        amplitudes[0] = 9;
        directions[1] = (5, 5);
        wavelengths[2] = 0.1;
        speeds[0] = 7;
        phases[1] = 3;

        Assert.Equal(before, WaterWave.Height(3.2, -1.4, 2.0, p));
    }

    [Fact]
    public void Height_StaysWithinMaxHeight()
    {
        var p = WaterParams.Default;
        for (double x = -50; x <= 50; x += 7)
        {
            for (double z = -50; z <= 50; z += 7)
            {
                for (double t = 0; t <= 20; t += 0.5)
                {
                    double h = WaterWave.Height(x, z, t, p);
                    Assert.True(Math.Abs(h) <= WaterParams.Default.MaxHeight + 1e-9, $"|h| = {h} at x={x}, z={z}, t={t}");
                }
            }
        }
    }

    [Fact]
    public void Default_MaxHeight_IsSumOfAmplitudes()
    {
        AssertClose(0.1155, WaterParams.Default.MaxHeight, 1e-12);
    }

    // #48: 旧値（0.077）では波が見えにくかったため、1.5 倍以上にする
    [Fact]
    public void Default_MaxHeight_IsAtLeast1Point5TimesThePreviousValue()
    {
        Assert.True(WaterParams.Default.MaxHeight >= 0.077 * 1.5 - 1e-9, $"MaxHeight = {WaterParams.Default.MaxHeight}");
    }

    // 水面の基準高さ（y+0.875）に波の最大を足しても、ブロックの上端（y+1.0）を超えない（上面と側面の継ぎ目を割らない）
    [Fact]
    public void Default_PeakAtSurface_StaysBelowBlockTop()
    {
        Assert.True(0.875 + WaterParams.Default.MaxHeight < 1.0, $"peak = {0.875 + WaterParams.Default.MaxHeight}");
    }

    [Fact]
    public void FirstWave_RepeatsAfterItsPeriod()
    {
        // 周期 = 波長 6.0 / 速さ 0.8 = 7.5
        var p = SingleWave(0, 0.04);
        AssertClose(WaterWave.Height(3.2, -1.4, 2.0, p), WaterWave.Height(3.2, -1.4, 2.0 + 7.5, p), 1e-9);
    }

    [Fact]
    public void SecondWave_RepeatsAfterItsPeriod()
    {
        // 周期 = 3.1 / 1.1
        var p = SingleWave(1, 0.025);
        double period = 3.1 / 1.1;
        AssertClose(WaterWave.Height(-4.0, 6.5, 1.0, p), WaterWave.Height(-4.0, 6.5, 1.0 + period, p), 1e-9);
    }

    [Fact]
    public void ThirdWave_RepeatsAfterItsPeriod()
    {
        // 周期 = 1.7 / 1.5
        var p = SingleWave(2, 0.012);
        double period = 1.7 / 1.5;
        AssertClose(WaterWave.Height(8.0, 0.5, 3.3, p), WaterWave.Height(8.0, 0.5, 3.3 + period, p), 1e-9);
    }

    [Fact]
    public void Slope_MatchesCentralDifference()
    {
        var p = WaterParams.Default;
        const double step = 1e-4;
        double[] xs = { -12.3, -3.0, 0.0, 0.7, 2.5, 5.0, 9.1, 14.4, -20.8, 31.6 };
        double[] zs = { 4.2, -7.7, 0.0, 1.1, -2.9, 6.3, -10.0, 3.3, 22.0, -0.4 };
        double t = 1.37;

        for (int i = 0; i < xs.Length; i++)
        {
            double x = xs[i];
            double z = zs[i];
            var slope = WaterWave.Slope(x, z, t, p);

            double hxNumeric = (WaterWave.Height(x + step, z, t, p) - WaterWave.Height(x - step, z, t, p)) / (2 * step);
            double hzNumeric = (WaterWave.Height(x, z + step, t, p) - WaterWave.Height(x, z - step, t, p)) / (2 * step);

            AssertClose(hxNumeric, slope.Hx, 1e-6);
            AssertClose(hzNumeric, slope.Hz, 1e-6);
        }
    }

    [Fact]
    public void Height_IsNotConstant()
    {
        var p = WaterParams.Default;
        double a = WaterWave.Height(0, 0, 0, p);
        double b = WaterWave.Height(2.5, 1.0, 0, p);
        double c = WaterWave.Height(0, 0, 1.3, p);
        Assert.NotEqual(a, b);
        Assert.NotEqual(a, c);
    }
}
