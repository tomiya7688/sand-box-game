namespace SandBox.Core;

/// <summary>
/// 水の色・透明度・泡の式。出典は仕様書 docs/superpowers/specs/2026-12-13-visual-design.md 第 4.d 節「水」。
/// Core がこの式と定数の唯一の出所で、水のシェーダは uniform としてここから値を受け取る。
/// </summary>
public static class WaterShading
{
    /// <summary>深さの減衰の速さ。depthFactor = 1 − exp(−DepthFalloff × depth01)。</summary>
    public const double DepthFalloff = 2.0;

    /// <summary>水面（深さ 0）の不透明度。</summary>
    public const double AlphaShallow = 0.55;

    /// <summary>深い所（深さ 1）の不透明度。</summary>
    public const double AlphaDeep = 0.80;

    /// <summary>空の反射（フレネル）の指数。f = pow(1 − dot(N, V), FresnelPower)。</summary>
    public const double FresnelPower = 3.0;

    /// <summary>空の反射の混ぜる上限。f × FresnelMax まで sky_horizon を混ぜる。</summary>
    public const double FresnelMax = 0.6;

    /// <summary>
    /// 泡の線の幅（ブロック単位）。固体に接する辺から、この距離以内を線にする（#62）。
    /// 以前の岸の帯（頂点ごとの 1 ブロック幅）は使わない。
    /// </summary>
    public const double FoamLineWidth = 0.125;

    /// <summary>泡の色を最終色へ混ぜる上限。最終色 = mix(水の色, 泡の色, foam × FoamMix)。</summary>
    public const double FoamMix = 0.85;

    /// <summary>泡の脈動。0.6 + 0.4 * sin(...) の 0.6。</summary>
    public const double FoamPulseBase = 0.6;

    /// <summary>泡の脈動。0.6 + 0.4 * sin(...) の 0.4。</summary>
    public const double FoamPulseAmplitude = 0.4;

    /// <summary>
    /// 深さの割合 = 1 − exp(−DepthFalloff × depth01)。depth01 = 0 で 0、1 で約 0.864665。
    /// </summary>
    public static double DepthFactor(double depth01)
    {
        return 1 - Math.Exp(-DepthFalloff * depth01);
    }

    /// <summary>水の不透明度 = lerp(AlphaShallow, AlphaDeep, DepthFactor(depth01))。</summary>
    public static double Alpha(double depth01)
    {
        return Lerp(AlphaShallow, AlphaDeep, DepthFactor(depth01));
    }

    /// <summary>
    /// 水の色（0〜255）。lerp(WaterShallow, WaterDeep, DepthFactor(depth01)) の各チャンネル。
    /// </summary>
    public static (double R, double G, double B) Color(double depth01)
    {
        double t = DepthFactor(depth01);
        Rgb8 shallow = VisualPalette.WaterShallow;
        Rgb8 deep = VisualPalette.WaterDeep;
        return (
            Lerp(shallow.R, deep.R, t),
            Lerp(shallow.G, deep.G, t),
            Lerp(shallow.B, deep.B, t));
    }

    /// <summary>
    /// 泡の線の強さ = 1 − smoothstep(0, FoamLineWidth, distance)。distance は固体に接する辺までの距離（ブロック単位）。
    /// 辺で 1、線の幅以上で 0。波の位相によるむらはシェーダ側で掛ける（ここには入れない）。
    /// </summary>
    public static double FoamLine(double distance)
    {
        double t = Math.Clamp(distance / FoamLineWidth, 0.0, 1.0);
        return 1 - t * t * (3 - 2 * t);
    }

    private static double Lerp(double a, double b, double t)
    {
        return a + (b - a) * t;
    }
}
