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

    [Fact]
    public void Height_AtOrigin_TimeZero_MatchesHandComputedValue()
    {
        // 0.025 * sin(1.7) + 0.012 * sin(4.1) ≒ 0.014972
        Assert.Equal(0.014972, WaterWave.Height(0, 0, 0, WaterParams.Default), 4);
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
                    Assert.True(Math.Abs(h) <= 0.077 + 1e-9, $"|h| = {h} at x={x}, z={z}, t={t}");
                }
            }
        }
    }

    [Fact]
    public void Default_MaxHeight_IsSumOfAmplitudes()
    {
        Assert.Equal(0.077, WaterParams.Default.MaxHeight, 12);
    }

    [Fact]
    public void FirstWave_RepeatsAfterItsPeriod()
    {
        // 周期 = 波長 6.0 / 速さ 0.8 = 7.5
        var p = SingleWave(0, 0.04);
        Assert.Equal(WaterWave.Height(3.2, -1.4, 2.0, p), WaterWave.Height(3.2, -1.4, 2.0 + 7.5, p), 9);
    }

    [Fact]
    public void SecondWave_RepeatsAfterItsPeriod()
    {
        // 周期 = 3.1 / 1.1
        var p = SingleWave(1, 0.025);
        double period = 3.1 / 1.1;
        Assert.Equal(WaterWave.Height(-4.0, 6.5, 1.0, p), WaterWave.Height(-4.0, 6.5, 1.0 + period, p), 9);
    }

    [Fact]
    public void ThirdWave_RepeatsAfterItsPeriod()
    {
        // 周期 = 1.7 / 1.5
        var p = SingleWave(2, 0.012);
        double period = 1.7 / 1.5;
        Assert.Equal(WaterWave.Height(8.0, 0.5, 3.3, p), WaterWave.Height(8.0, 0.5, 3.3 + period, p), 9);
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

            Assert.Equal(hxNumeric, slope.Hx, 6);
            Assert.Equal(hzNumeric, slope.Hz, 6);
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
