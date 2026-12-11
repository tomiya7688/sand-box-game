using Godot;
using SandBox.Core;

namespace SandBox.GodotLayer;

/// <summary>VisualPalette の値から Environment（空・霧・環境光・トーンマップ・Glow）を組み立てる。</summary>
public static class EnvironmentBuilder
{
    public static Godot.Environment Build(bool glowEnabled)
    {
        var sky = new ProceduralSkyMaterial
        {
            SkyTopColor = ToColor(VisualPalette.SkyTop),
            SkyHorizonColor = ToColor(VisualPalette.SkyHorizon),
            GroundHorizonColor = ToColor(VisualPalette.GroundHorizon),
            GroundBottomColor = ToColor(VisualPalette.GroundBottom),
            SkyCurve = VisualPalette.SkyCurve,
        };

        var env = new Godot.Environment
        {
            BackgroundMode = Godot.Environment.BGMode.Sky,
            Sky = new Sky { SkyMaterial = sky },

            AmbientLightSource = Godot.Environment.AmbientSource.Color,
            AmbientLightColor = ToColor(VisualPalette.Ambient),
            AmbientLightEnergy = VisualPalette.AmbientEnergy,

            // 距離霧のみ（高さ霧なし）
            FogEnabled = true,
            FogLightColor = ToColor(VisualPalette.Fog),
            FogDensity = VisualPalette.FogDensity,
            FogSkyAffect = VisualPalette.FogSkyAffect,

            TonemapMode = Godot.Environment.ToneMapper.Filmic,
            TonemapWhite = VisualPalette.TonemapWhite,
            TonemapExposure = VisualPalette.TonemapExposure,

            AdjustmentEnabled = true,
            AdjustmentBrightness = VisualPalette.AdjustBrightness,
            AdjustmentContrast = VisualPalette.AdjustContrast,
            AdjustmentSaturation = VisualPalette.AdjustSaturation,
        };

        ApplyGlow(env, glowEnabled);
        return env;
    }

    public static void ApplyGlow(Godot.Environment env, bool glowEnabled)
    {
        env.GlowEnabled = glowEnabled;
        env.GlowIntensity = VisualPalette.GlowIntensity;
        env.GlowHdrThreshold = VisualPalette.GlowHdrThreshold;
        env.GlowBloom = VisualPalette.GlowBloom;
    }

    public static Color ToColor(Rgb8 c) => new(c.R / 255f, c.G / 255f, c.B / 255f);
}
