namespace SandBox.Core;

/// <summary>8 ビットの RGB 色（0〜255）。Godot の Color に依存しない。</summary>
public readonly record struct Rgb8(byte R, byte G, byte B);

/// <summary>
/// 見た目（空・霧・光・後処理）の定数。値の出典は仕様書
/// docs/superpowers/specs/2026-12-13-visual-design.md の各節。
/// Godot 側（EnvironmentBuilder・SunBuilder）はここからだけ値を読む。
/// </summary>
public static class VisualPalette
{
    // 第 4.b 節「パレット」表（コテージコア寄りの初期案。画像を見て調整する）

    /// <summary>天頂（くすんだ空色）。第 4.b 節 sky_top。</summary>
    public static readonly Rgb8 SkyTop = new(124, 170, 206);

    /// <summary>地平線（クリーム〜桃のやわらかい色）。第 4.b 節 sky_horizon。</summary>
    public static readonly Rgb8 SkyHorizon = new(247, 222, 186);

    /// <summary>地平線より下（見えにくいが下を向いたとき）。第 4.b 節 ground_horizon。</summary>
    public static readonly Rgb8 GroundHorizon = new(226, 200, 168);

    /// <summary>真下（くすんだ茶灰）。第 4.b 節 ground_bottom。</summary>
    public static readonly Rgb8 GroundBottom = new(150, 140, 120);

    /// <summary>距離霧（sky_horizon より少し深い）。第 4.b 節 fog。</summary>
    public static readonly Rgb8 Fog = new(238, 214, 182);

    /// <summary>太陽光（暖かい白）。第 4.a 節「太陽」の色。</summary>
    public static readonly Rgb8 Sun = new(255, 236, 204);

    /// <summary>環境光（空のやや冷たい青）。第 4.a 節「環境光」の色。</summary>
    public static readonly Rgb8 Ambient = new(176, 188, 208);

    /// <summary>
    /// 太陽へ向かう向き（光が来る方向）。第 4.a 節「太陽」: L = normalize(0.45, 0.75, 0.50) ≒ (0.447, 0.744, 0.496)。
    /// 光の進む向きは −L。
    /// </summary>
    public static readonly Vec3 SunDirection = Normalize(0.45f, 0.75f, 0.50f);

    // 第 4.a 節「太陽・環境光」
    /// <summary>太陽のエネルギー（初期案）。第 4.a 節「太陽」。</summary>
    public const float SunEnergy = 1.15f;

    /// <summary>環境光のエネルギー。第 4.a 節「環境光」。</summary>
    public const float AmbientEnergy = 0.7f;

    // 第 4.b 節「空」「霧」
    /// <summary>ProceduralSky の SkyCurve（初期案）。第 4.b 節「空」。</summary>
    public const float SkyCurve = 0.15f;

    /// <summary>霧の密度。第 4.b 節「霧」。式は 1 − exp(−距離 × 密度)。</summary>
    public const float FogDensity = 0.012f;

    /// <summary>霧が空の色にどれだけ影響するか。第 4.b 節「霧」。</summary>
    public const float FogSkyAffect = 0.25f;

    // 第 4.e 節「後処理」表
    /// <summary>トーンマップ（Filmic）の白点。第 4.e 節。</summary>
    public const float TonemapWhite = 6.0f;

    /// <summary>トーンマップの露出。第 4.e 節。</summary>
    public const float TonemapExposure = 1.0f;

    /// <summary>調整の明るさ。第 4.e 節「調整」。</summary>
    public const float AdjustBrightness = 1.0f;

    /// <summary>調整のコントラスト。第 4.e 節「調整」。</summary>
    public const float AdjustContrast = 1.00f;

    /// <summary>調整の彩度。第 4.e 節「調整」。</summary>
    public const float AdjustSaturation = 1.00f;

    /// <summary>Glow の強さ。第 4.e 節「Glow」。水の光沢と太陽だけが光る想定。</summary>
    public const float GlowIntensity = 0.25f;

    /// <summary>Glow が効き始める HDR のしきい値。第 4.e 節「Glow」。</summary>
    public const float GlowHdrThreshold = 1.0f;

    /// <summary>Glow のにじみ。第 4.e 節「Glow」。</summary>
    public const float GlowBloom = 0.0f;

    // 第 4.a 節「影」（Orthogonal・分割なし。有効かどうかは GraphicsPresets が決める）
    /// <summary>影のバイアス（初期案。画像でアクネと浮きを見て較正する）。第 4.a 節「影」。</summary>
    public const float ShadowBias = 0.05f;

    /// <summary>影の法線バイアス（初期案。画像で較正する）。第 4.a 節「影」。</summary>
    public const float ShadowNormalBias = 1.0f;

    /// <summary>影のぼかし（初期案）。第 4.a 節「影」。</summary>
    public const float ShadowBlur = 1.5f;

    // 第 4.d 節「水」（水の色と泡。画像を見て調整する初期案）

    /// <summary>水の浅い色（水面に近い）。第 4.d 節 water_shallow。</summary>
    public static readonly Rgb8 WaterShallow = new(132, 204, 196);

    /// <summary>水の深い色（深いほど濃い）。第 4.d 節 water_deep。</summary>
    public static readonly Rgb8 WaterDeep = new(24, 80, 112);

    /// <summary>岸の泡の色。第 4.d 節 foam。</summary>
    public static readonly Rgb8 Foam = new(250, 246, 236);

    /// <summary>水の粗さ（光沢の強さ）。第 4.d 節「水」ROUGHNESS。</summary>
    public const float WaterRoughness = 0.12f;

    private static Vec3 Normalize(float x, float y, float z)
    {
        float length = MathF.Sqrt(x * x + y * y + z * z);
        return new Vec3(x / length, y / length, z / length);
    }
}
