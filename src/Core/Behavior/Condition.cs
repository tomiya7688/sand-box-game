namespace SandBox.Core;

/// <summary>遷移の条件。種類は、経過（Timer）・信号（SignalAtLeast）・右クリック（PlayerInteract）・プレイヤーが上に乗っている（PlayerOn）・隣接（Neighbor）・所持（Has）・確率（Chance）・操作者の数値（StatBelow）と、組み合わせ（All・Any・Not）、常に偽（Never）、数値の範囲（Stat）を加えた 13 種。</summary>
public abstract record Condition;

/// <summary>指定ティック数が経過した。</summary>
public sealed record TimerCondition(int Ticks) : Condition;

/// <summary>隣接からの信号が指定値以上。</summary>
public sealed record SignalAtLeastCondition(int Level) : Condition;

/// <summary>分数 Num/Den（0 ≤ Num ≤ Den）の確率で、1 ティックごとに真になる。判定は r % Den &lt; Num で、r は世界の seed・定義 ID の FNV-1a・位置（x, y, z）・ワールドのティック数・条件の通し番号を Mix64 で混ぜた値。</summary>
public sealed record ChanceCondition(int Num, int Den) : Condition;

/// <summary>プレイヤーが右クリックした。</summary>
public sealed record PlayerInteractCondition : Condition;

/// <summary>
/// プレイヤーの体が、このブロックの上に接している（感圧板など）。毎ティックの判定。
/// 判定は <see cref="BehaviorEngine.StandingProbe"/> に任せる。探針が無ければ偽（プレイヤーがいないのと同じ）。
/// </summary>
public sealed record PlayerOnCondition : Condition;

/// <summary>全ての条件を満たす。</summary>
public sealed record AllCondition(IReadOnlyList<Condition> Items) : Condition;

/// <summary>いずれかの条件を満たす。</summary>
public sealed record AnyCondition(IReadOnlyList<Condition> Items) : Condition;

/// <summary>中の条件を否定する。</summary>
public sealed record NotCondition(Condition Inner) : Condition;

/// <summary>隣のブロック（と状態）が一致する。Block か State の少なくとも一方を持つ。</summary>
public sealed record NeighborCondition(NeighborDir Dir, string? Block, string? State) : Condition;

/// <summary>操作したプレイヤーが Item を Count 個以上持っている。操作者がいなければ、この条件を含む遷移は飛ばす。</summary>
public sealed record HasItemCondition(string Item, int Count) : Condition;

/// <summary>操作者の数値 Stat（mods/&lt;ns&gt;/stats の ID か短い名前）が Value 未満。操作者がいなければ、この条件を含む遷移は飛ばす。</summary>
public sealed record StatBelowCondition(string Stat, int Value) : Condition;

/// <summary>数値（Stat）が AtLeast 以上・AtMost 以下。少なくとも一方を持つ。操作者がいなければ、この条件を含む遷移は飛ばす。</summary>
public sealed record StatCondition(string Stat, int? AtLeast, int? AtMost) : Condition;

/// <summary>常に偽（存在しない参照を持つ条件の置き換え用）。</summary>
public sealed record NeverCondition : Condition;
