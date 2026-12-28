namespace SandBox.Core;

/// <summary>状態機械の定義。Initial は States に存在する。</summary>
public record BehaviorDefinition(string Id, string Initial, IReadOnlyDictionary<string, StateDefinition> States)
{
    /// <summary>状態名の UTF-8 バイト数の上限。読込側（BehaviorJson）と保存側（ChunkSerializer）で共有する。</summary>
    public const int MaxStateNameBytes = 256;

    /// <summary>右クリックを操作（Interact）にするか。"interact": true の宣言。false なら右クリックは設置のまま。</summary>
    public bool Interact { get; init; }
}

/// <summary>状態。Signal はこの状態が出す信号（0〜15、無ければ null）。</summary>
public record StateDefinition(string? Animation, int? Signal, IReadOnlyList<Transition> Transitions)
{
    /// <summary>この状態に入ったときの作用（順に実行）。無ければ空。</summary>
    public IReadOnlyList<StateEffect> OnEnter { get; init; } = Array.Empty<StateEffect>();
}

/// <summary>遷移。上から順に評価し、最初に条件を満たしたものを採る。</summary>
public record Transition(Condition When, string To);
