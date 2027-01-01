namespace SandBox.Core;

/// <summary>
/// プレイヤー座標の保存前の検査（Issue #191）。有限でない値（NaN、無限大）は保存せず、直前の有限な値を保つ。
/// </summary>
public static class FiniteCoordinate
{
    /// <summary>value が有限ならそのまま返す。NaN や無限大なら lastFinite を返す。</summary>
    public static double Keep(double value, double lastFinite) => double.IsFinite(value) ? value : lastFinite;

    /// <summary>
    /// 経過時間を保存タイマーに足す（Issue #191・#192）。有限で正の経過時間だけ足す。
    /// NaN・無限大・負の値は無視し、タイマーは変えない（負を足すと次の保存が大幅に遅れるため）。
    /// </summary>
    public static double AddElapsed(double timer, double delta) =>
        double.IsFinite(delta) && delta > 0 ? Keep(timer + delta, timer) : timer;
}
