namespace SandBox.Core;

/// <summary>キーフレームアニメーション。回転は度数。</summary>
public record AnimationDefinition(string Id, float Duration, bool Loop, IReadOnlyList<Keyframe> Keyframes);

/// <summary>キーフレーム。Rotation は度数。</summary>
public readonly record struct Keyframe(float Time, Vec3 Position, Vec3 Rotation, Vec3 Scale);

/// <summary>アニメーション定義の ID 引きレジストリ。</summary>
public class AnimationRegistry
{
    private readonly Dictionary<string, AnimationDefinition> _byId = new();

    public int Count => _byId.Count;

    /// <summary>登録する。ID が重複していれば例外。</summary>
    public void Register(AnimationDefinition def)
    {
        if (!_byId.TryAdd(def.Id, def))
            throw new InvalidOperationException($"アニメーションの ID が重複しています: {def.Id}");
    }

    public bool TryGet(string id, out AnimationDefinition def) => _byId.TryGetValue(id, out def!);
}
