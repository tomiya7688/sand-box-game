namespace SandBox.Core;

/// <summary>定期保存（自動保存）の設定。Godot に依存しない。</summary>
public static class AutosaveSettings
{
    /// <summary>既定の保存間隔（秒）。</summary>
    public const double DefaultIntervalSeconds = 30.0;

    /// <summary>保存間隔の値を有効な範囲にする。0 以下・非有限（NaN、無限大）は既定値に戻す。</summary>
    public static double NormalizeIntervalSeconds(double seconds) =>
        double.IsFinite(seconds) && seconds > 0 ? seconds : DefaultIntervalSeconds;
}
