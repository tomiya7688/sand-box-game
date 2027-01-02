namespace SandBox.Core;

/// <summary>
/// 落下ダメージの規則（Issue #479）。落下距離（ブロック単位）だけから決まる純粋な関数。
/// 設計 docs/superpowers/specs/2026-12-28-player-survival-numbers-design.md 第 4 節: ダメージ = max(0, floor(落下距離) - 3)。
/// 配線: <see cref="PlayerMotion"/> が着地のたびに落下距離をここに渡し、PC 版とブラウザ版が同じ規則で体力を減らす（#479）。
/// </summary>
public static class FallDamage
{
    /// <summary>無傷で落ちられる距離（ブロック）。これ以下はダメージ 0。</summary>
    public const int Threshold = 3;

    /// <summary>落下距離（ブロック単位）からダメージを返す。0 以下・NaN は 0。</summary>
    public static int ForHeight(double blocks)
    {
        if (double.IsNaN(blocks) || blocks <= Threshold)
        {
            return 0;
        }

        // 大きすぎる値の int 変換を避けるため、先に上限で止める。
        var floor = Math.Floor(Math.Min(blocks, int.MaxValue));
        return (int)floor - Threshold;
    }

    /// <summary>
    /// 落下距離と係数（足の下のブロックの fall_multiplier。液体は 0）からダメージを返す（#467）。
    /// 係数を掛けた後の端数は切り捨てる。係数が 0 以下・NaN のときは 0。係数 1 は <see cref="ForHeight(double)"/> と同じ。
    /// </summary>
    public static int ForHeight(double blocks, double multiplier)
    {
        if (double.IsNaN(multiplier) || multiplier <= 0) return 0;
        var damage = ForHeight(blocks) * multiplier;
        return (int)Math.Min(Math.Floor(damage), int.MaxValue);
    }
}
