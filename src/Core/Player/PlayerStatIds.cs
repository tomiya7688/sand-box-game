namespace SandBox.Core;

/// <summary>
/// mods/base/stats の数値のうち、効果（damage・restore_hunger）と保存の読み書きが名指しで使う ID。
/// 数値の定義そのもの（範囲・変化・倒れる条件）は JSON から読み、ここには ID の名前だけを置く。
/// </summary>
public static class PlayerStatIds
{
    /// <summary>体力。0 で倒れる（mods/base/stats/health.json）。</summary>
    public const string Health = "health";

    /// <summary>空腹。mods/base/stats/hunger.json。</summary>
    public const string Hunger = "hunger";
}
