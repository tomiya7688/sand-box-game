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
}
