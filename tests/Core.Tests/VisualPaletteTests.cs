using SandBox.Core;
using Xunit;

namespace Core.Tests;

/// <summary>
/// VisualPalette の値が仕様書（docs/superpowers/specs/2026-12-13-visual-design.md）の
/// 第 4.a（太陽・環境光）・第 4.b（パレット）・第 4.e（後処理）の表と一致することを確かめる。
/// </summary>
public class VisualPaletteTests
{
    private static Rgb8 PickColor(string name) => name switch
    {
        "SkyTop" => VisualPalette.SkyTop,
        "SkyHorizon" => VisualPalette.SkyHorizon,
        "GroundHorizon" => VisualPalette.GroundHorizon,
        "GroundBottom" => VisualPalette.GroundBottom,
        "Fog" => VisualPalette.Fog,
        "Sun" => VisualPalette.Sun,
        "Ambient" => VisualPalette.Ambient,
        "WaterShallow" => VisualPalette.WaterShallow,
        "WaterDeep" => VisualPalette.WaterDeep,
        "Foam" => VisualPalette.Foam,
        _ => throw new ArgumentException(name),
    };

    // 第 4.b 節 パレット表（RGB は 0〜255 の整数）
    [Theory]
    [InlineData("SkyTop", 124, 170, 206)]
    [InlineData("SkyHorizon", 247, 222, 186)]
    [InlineData("GroundHorizon", 226, 200, 168)]
    [InlineData("GroundBottom", 150, 140, 120)]
    [InlineData("Fog", 238, 214, 182)]
    [InlineData("Sun", 255, 236, 204)]
    [InlineData("Ambient", 176, 188, 208)]
    [InlineData("WaterShallow", 132, 204, 196)]
    [InlineData("WaterDeep", 24, 80, 112)]
    [InlineData("Foam", 250, 246, 236)]
    public void Color_MatchesSpecPaletteTable(string name, byte r, byte g, byte b)
    {
        Assert.Equal(new Rgb8(r, g, b), PickColor(name));
    }

    // 第 4.a 節 太陽: L = normalize(0.45, 0.75, 0.50)
    [Fact]
    public void SunDirection_HasUnitLength()
    {
        var d = VisualPalette.SunDirection;
        double length = Math.Sqrt(d.X * d.X + d.Y * d.Y + d.Z * d.Z);
        Assert.InRange(length, 1 - 1e-6, 1 + 1e-6);
    }

    // 第 4.a 節 太陽: (0.447, 0.744, 0.496) ±0.001
    [Fact]
    public void SunDirection_ComponentsMatchSpec()
    {
        var d = VisualPalette.SunDirection;
        Assert.InRange(d.X, 0.447 - 0.001, 0.447 + 0.001);
        Assert.InRange(d.Y, 0.744 - 0.001, 0.744 + 0.001);
        Assert.InRange(d.Z, 0.496 - 0.001, 0.496 + 0.001);
    }

    // 第 4.a・4.b・4.e 節のスカラー定数
    [Fact]
    public void ScalarConstants_MatchSpec()
    {
        Assert.Equal(1.15f, VisualPalette.SunEnergy);        // 4.a 太陽 エネルギー（初期案）
        Assert.Equal(0.7f, VisualPalette.AmbientEnergy);     // 4.a 環境光 エネルギー
        Assert.Equal(0.15f, VisualPalette.SkyCurve);         // 4.b 空 SkyCurve 初期案
        Assert.Equal(0.006f, VisualPalette.FogDensity);      // 4.b 霧 FogDensity（#476: 0.012 → 0.006）
        Assert.Equal(0.5f, VisualPalette.FogSkyAffect);      // 4.b 霧 FogSkyAffect
        Assert.Equal(6.0f, VisualPalette.TonemapWhite);      // 4.e トーンマップ TonemapWhite
        Assert.Equal(1.0f, VisualPalette.TonemapExposure);   // 4.e トーンマップ TonemapExposure
        Assert.Equal(1.0f, VisualPalette.AdjustBrightness);  // 4.e 調整 Brightness
        Assert.Equal(1.00f, VisualPalette.AdjustContrast);   // 4.e 調整 Contrast
        Assert.Equal(1.00f, VisualPalette.AdjustSaturation); // 4.e 調整 Saturation
        Assert.Equal(0.25f, VisualPalette.GlowIntensity);    // 4.e Glow Intensity
        Assert.Equal(1.0f, VisualPalette.GlowHdrThreshold);  // 4.e Glow HdrThreshold
        Assert.Equal(0.0f, VisualPalette.GlowBloom);         // 4.e Glow Bloom
        Assert.Equal(0.12f, VisualPalette.WaterRoughness);   // 4.d 水 ROUGHNESS
    }

    // 第 4.a 節 影の定数（初期案。較正したら値と理由を台帳に残す）
    [Fact]
    public void ShadowConstants_MatchCalibratedValues()
    {
        Assert.Equal(0.05f, VisualPalette.ShadowBias);
        Assert.Equal(1.0f, VisualPalette.ShadowNormalBias);
        Assert.Equal(1.5f, VisualPalette.ShadowBlur);
    }
}
