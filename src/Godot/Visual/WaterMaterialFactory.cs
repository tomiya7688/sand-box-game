using Godot;
using SandBox.Core;

namespace SandBox.GodotLayer;

/// <summary>
/// 水の材質（water.gdshader）を作る。定数は Core（WaterParams・WaterShading・VisualPalette）から
/// uniform として渡す。シェーダや GDScript に同じ数値を書き写さない。
/// </summary>
public static class WaterMaterialFactory
{
    private const string ShaderPath = "res://src/Godot/Visual/Shaders/water.gdshader";

    /// <summary>直近に作った水の材質。時刻の固定（SetTimeOverride）の対象。</summary>
    private static ShaderMaterial? _material;

    /// <summary>時刻の固定の値。負なら TIME を使う。</summary>
    private static float _timeOverride = -1f;

    public static ShaderMaterial Create()
    {
        var shader = ResourceLoader.Load<Shader>(ShaderPath);
        var material = new ShaderMaterial { Shader = shader };
        ApplyWaveUniforms(material);

        // 色・透明度・泡・反射の定数
        material.SetShaderParameter("depth_falloff", (float)WaterShading.DepthFalloff);
        // 試作: 浅瀬をより透かして深さの差を広げる（仕様値は WaterShading.AlphaShallow = 0.55）
        material.SetShaderParameter("alpha_shallow", 0.35f);
        material.SetShaderParameter("alpha_deep", (float)WaterShading.AlphaDeep);
        material.SetShaderParameter("fresnel_power", (float)WaterShading.FresnelPower);
        material.SetShaderParameter("fresnel_max", (float)WaterShading.FresnelMax);
        material.SetShaderParameter("foam_start", (float)WaterShading.FoamStart);
        material.SetShaderParameter("foam_end", (float)WaterShading.FoamEnd);
        material.SetShaderParameter("foam_mix", (float)WaterShading.FoamMix);
        material.SetShaderParameter("foam_pulse_base", (float)WaterShading.FoamPulseBase);
        material.SetShaderParameter("foam_pulse_amplitude", (float)WaterShading.FoamPulseAmplitude);
        material.SetShaderParameter("water_roughness", VisualPalette.WaterRoughness);

        material.SetShaderParameter("water_shallow", ToColor(VisualPalette.WaterShallow));
        material.SetShaderParameter("water_deep", ToColor(VisualPalette.WaterDeep));
        material.SetShaderParameter("foam_color", ToColor(VisualPalette.Foam));
        material.SetShaderParameter("sky_horizon", ToColor(VisualPalette.SkyHorizon));

        material.SetShaderParameter("time_override", _timeOverride);
        _material = material;
        return material;
    }

    /// <summary>波の定数を water_wave.gdshaderinc の uniform へ渡す。水の材質と比較用シェーダの両方が使う。</summary>
    public static void ApplyWaveUniforms(ShaderMaterial material)
    {
        var wave = WaterParams.Default;
        material.SetShaderParameter("wave_amp", ToVector3(wave.Amplitudes));
        material.SetShaderParameter("wave_wavelength", ToVector3(wave.Wavelengths));
        material.SetShaderParameter("wave_speed", ToVector3(wave.Speeds));
        material.SetShaderParameter("wave_phase", ToVector3(wave.Phases));
        material.SetShaderParameter("wave_dir0", ToVector2(wave.Directions[0]));
        material.SetShaderParameter("wave_dir1", ToVector2(wave.Directions[1]));
        material.SetShaderParameter("wave_dir2", ToVector2(wave.Directions[2]));
    }

    /// <summary>水の時刻を固定する（検査用）。負の値で TIME に戻す。</summary>
    public static void SetTimeOverride(float seconds)
    {
        _timeOverride = seconds;
        _material?.SetShaderParameter("time_override", seconds);
    }

    private static Vector3 ToVector3(System.Collections.Generic.IReadOnlyList<double> v)
        => new((float)v[0], (float)v[1], (float)v[2]);

    private static Vector2 ToVector2((double X, double Z) v)
        => new((float)v.X, (float)v.Z);

    private static Color ToColor(Rgb8 c)
        => new(c.R / 255f, c.G / 255f, c.B / 255f);
}
