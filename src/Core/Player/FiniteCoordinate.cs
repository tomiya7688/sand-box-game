namespace SandBox.Core;

/// <summary>
/// プレイヤー座標の保存前の検査（Issue #191）。有限でない値（NaN、無限大）は保存せず、直前の有限な値を保つ。
/// </summary>
public static class FiniteCoordinate
{
    /// <summary>value が有限ならそのまま返す。NaN や無限大なら lastFinite を返す。</summary>
    public static double Keep(double value, double lastFinite) => double.IsFinite(value) ? value : lastFinite;
}
