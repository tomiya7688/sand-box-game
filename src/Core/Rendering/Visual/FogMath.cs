namespace SandBox.Core;

/// <summary>
/// 距離霧の割合の予測式。出典は仕様書 docs/superpowers/specs/2026-12-13-visual-design.md 第 4.b 節「霧」。
/// Godot の深度霧が指数式かどうかは仕様書で未確認のため、画像の実測と合わなければこの式を直す。
/// </summary>
public static class FogMath
{
    /// <summary>
    /// 霧の割合 = 1 − exp(−距離 × 密度)。距離が 0 以下のときは 0 を返す。
    /// </summary>
    public static double Factor(double distance, double density)
    {
        if (distance <= 0)
        {
            return 0;
        }

        return 1 - Math.Exp(-distance * density);
    }
}
