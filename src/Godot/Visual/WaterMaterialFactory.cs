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

    // 見た目だけの調整値。仕様書 4.d の値（Core の WaterShading・VisualPalette）は変えず、
    // 描画ではこちらを使う（浅瀬は底が透けるエメラルド、深みは濃い青）。
    private const float AlphaShallow = 0.08f;
    private const float AlphaDeep = 0.96f;
    private const float FresnelPower = 5.0f;
    private const float FresnelMax = 0.25f;
    private const float Specular = 0.1f;
    private const float RippleMix = 0.35f;
    private static readonly Color Shallow = new(0.0f, 0.90f, 1.0f);
    private static readonly Color Deep = new(0.0f, 0.06f, 0.24f);
    private static readonly Color Reflection = new(0.55f, 0.78f, 0.95f);
    private static readonly Color Ripple = new(0.80f, 0.98f, 1.00f);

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
        material.SetShaderParameter("alpha_shallow", AlphaShallow);
        material.SetShaderParameter("alpha_deep", AlphaDeep);
        material.SetShaderParameter("fresnel_power", FresnelPower);
        material.SetShaderParameter("fresnel_max", FresnelMax);
        material.SetShaderParameter("foam_start", (float)WaterShading.FoamStart);
        material.SetShaderParameter("foam_end", (float)WaterShading.FoamEnd);
        material.SetShaderParameter("foam_mix", (float)WaterShading.FoamMix);
        material.SetShaderParameter("foam_pulse_base", (float)WaterShading.FoamPulseBase);
        material.SetShaderParameter("foam_pulse_amplitude", (float)WaterShading.FoamPulseAmplitude);
        material.SetShaderParameter("water_roughness", VisualPalette.WaterRoughness);

        material.SetShaderParameter("water_shallow", Shallow);
        material.SetShaderParameter("water_deep", Deep);
        material.SetShaderParameter("foam_color", ToColor(VisualPalette.Foam));
        material.SetShaderParameter("reflection_color", Reflection);
        material.SetShaderParameter("water_specular", Specular);
        material.SetShaderParameter("ripple_color", Ripple);
        material.SetShaderParameter("ripple_mix", RippleMix);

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
