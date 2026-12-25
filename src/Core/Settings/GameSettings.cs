namespace SandBox.Core;

/// <summary>ゲームの設定（マウス感度のみ。Issue #307）。</summary>
public sealed record GameSettings(double MouseSensitivity = GameSettings.DefaultMouseSensitivity)
{
    // PROVISIONAL: 既定値・有効範囲は未決定。決まったら直す。
    public const double DefaultMouseSensitivity = 0.003;
    public const double MinMouseSensitivity = 0.0005;
    public const double MaxMouseSensitivity = 0.02;
}
