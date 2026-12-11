namespace SandBox.Core;

/// <summary>
/// 面の向きによる拡散光の係数の予測式。出典は仕様書 docs/superpowers/specs/2026-12-13-visual-design.md
/// 第 4.a 節「太陽」の表（面の向き別の n·L）。面の明暗は実ライトで出すため、頂点色には焼かない（第 4.c 節）。
/// </summary>
public static class FaceBrightness
{
    /// <summary>
    /// 拡散光の係数 = max(0, n·L)。L は <see cref="VisualPalette.SunDirection"/>（太陽へ向かう向き）。
    /// 負になる面（太陽の反対側）は 0 で、環境光だけが当たる。
    /// </summary>
    public static double Diffuse(Vec3 normal)
    {
        var l = VisualPalette.SunDirection;
        double dot = normal.X * (double)l.X + normal.Y * (double)l.Y + normal.Z * (double)l.Z;
        return Math.Max(0, dot);
    }
}
