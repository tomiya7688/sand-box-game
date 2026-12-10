namespace SandBox.Core;

/// <summary>遷移の条件。種類ごとに派生レコードを持つ。</summary>
public abstract record Condition;

/// <summary>指定ティック数が経過した。</summary>
public sealed record TimerCondition(int Ticks) : Condition;

/// <summary>隣接からの信号が指定値以上。</summary>
public sealed record SignalAtLeastCondition(int Level) : Condition;

/// <summary>プレイヤーが右クリックした。</summary>
public sealed record PlayerInteractCondition : Condition;

/// <summary>全ての条件を満たす。</summary>
public sealed record AllCondition(IReadOnlyList<Condition> Items) : Condition;

/// <summary>いずれかの条件を満たす。</summary>
public sealed record AnyCondition(IReadOnlyList<Condition> Items) : Condition;
