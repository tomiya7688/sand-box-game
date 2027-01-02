namespace SandBox.Core;

/// <summary>キーフレームアニメーション。回転は度数。PivotOrNull が無いときは Pivot が既定値になる。</summary>
public sealed record AnimationDefinition
{
    /// <summary>pivot の既定値（パーツの中心）。位置引数の既定値には定数しか書けないため、null 許容の PivotOrNull を持つ。</summary>
    public static readonly Vec3 DefaultPivot = new(0.5f, 0.5f, 0.5f);

    /// <summary>
    /// キーフレーム 0 件は Sample が静止姿勢を黙って返すので、JSON の読み込みでも直接生成でも拒否する（Issue #156 項目 2）。
    /// （位置引数の record は、コンパイラがこの環境で compact constructor を受け付けないため、通常のコンストラクタで書く。）
    /// </summary>
    public AnimationDefinition(string id, float duration, bool loop, IReadOnlyList<Keyframe> keyframes, Vec3? pivotOrNull = null)
    {
        ArgumentNullException.ThrowIfNull(keyframes);
        if (keyframes.Count == 0)
            throw new ArgumentException($"キーフレームが 0 件のアニメーションは作れません: {id}", nameof(keyframes));
        Id = id;
        Duration = duration;
        Loop = loop;
        Keyframes = keyframes;
        PivotOrNull = pivotOrNull;
    }

    public string Id { get; init; }
    public float Duration { get; init; }
    public bool Loop { get; init; }
    public IReadOnlyList<Keyframe> Keyframes { get; init; }
    public Vec3? PivotOrNull { get; init; }

    /// <summary>回転の中心（各成分 0〜1、ブロック内の相対位置）。</summary>
    public Vec3 Pivot => PivotOrNull ?? DefaultPivot;
}

/// <summary>キーフレーム間の補間の曲線。</summary>
public enum Ease : byte { Linear, In, Out, InOut }

/// <summary>キーフレーム。Rotation は度数。Ease は次のキーフレームへの補間の曲線。</summary>
public readonly record struct Keyframe(float Time, Vec3 Position, Vec3 Rotation, Vec3 Scale, Ease Ease = Ease.Linear);

/// <summary>アニメーション定義の ID 引きレジストリ。</summary>
public class AnimationRegistry
{
    private readonly Dictionary<string, AnimationDefinition> _byId = new();

    public int Count => _byId.Count;

    /// <summary>登録する。ID が重複していれば例外。</summary>
    public void Register(AnimationDefinition def)
    {
        // キーフレーム 0 件は AnimationDefinition の生成の時点で拒否する（Issue #156 項目 2）
        if (!_byId.TryAdd(def.Id, def))
            throw new InvalidOperationException($"アニメーションの ID が重複しています: {def.Id}");
    }

    public bool TryGet(string id, out AnimationDefinition def) => _byId.TryGetValue(id, out def!);
}
