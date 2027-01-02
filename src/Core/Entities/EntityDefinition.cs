namespace SandBox.Core;

/// <summary>エンティティ定義（mods/&lt;ns&gt;/entities/*.json）。読み込みと検証だけを表し、出現や移動はまだ行わない。</summary>
public sealed record EntityDefinition(string Id, int Health, double Speed, EntitySpawn? Spawn, string? Behavior);

/// <summary>出現条件。On は読み込み時にブロックとして存在を確かめない（解決は後の段階）。</summary>
public sealed record EntitySpawn(string? On, EntityLightRange? Light, int? Limit);

/// <summary>明るさ（0〜15）の範囲。</summary>
public readonly record struct EntityLightRange(int Min, int Max);

/// <summary>読み込んだエンティティ定義の登録簿。ID の重複は拒否する。</summary>
public class EntityRegistry
{
    private readonly List<EntityDefinition> _entities = new();
    private readonly HashSet<string> _ids = new(StringComparer.Ordinal);

    public IReadOnlyList<EntityDefinition> All => _entities;

    /// <summary>登録できたら true。同じ ID が既にあれば false（登録しない）。</summary>
    public bool TryAdd(EntityDefinition def)
    {
        if (!_ids.Add(def.Id)) return false;
        _entities.Add(def);
        return true;
    }
}
