namespace SandBox.Core;

/// <summary>
/// 数値（stat）の定義の登録簿。ID は序数で比較する。
/// <see cref="Register"/> は同じ ID の二重登録で <see cref="InvalidOperationException"/>、<see cref="Replace"/> は未登録の ID で <see cref="InvalidOperationException"/>。
/// </summary>
public class StatRegistry
{
    private readonly Dictionary<string, StatDefinition> _defs = new(StringComparer.Ordinal);

    /// <summary>定義の一覧。ID の序数順。</summary>
    public IReadOnlyList<StatDefinition> All =>
        _defs.Values.OrderBy(d => d.Id, StringComparer.Ordinal).ToList();

    /// <summary>定義を登録する。同じ ID が既にあれば <see cref="InvalidOperationException"/>。</summary>
    public void Register(StatDefinition def)
    {
        if (_defs.ContainsKey(def.Id))
        {
            throw new InvalidOperationException($"数値の ID '{def.Id}' は既に登録されている。");
        }

        _defs[def.Id] = def;
    }

    /// <summary>ID の定義を取り出す。無ければ false。</summary>
    public bool TryGet(string id, out StatDefinition def) => _defs.TryGetValue(id, out def!);

    /// <summary>同じ ID の定義を差し替える。未登録の ID なら <see cref="InvalidOperationException"/>。</summary>
    public void Replace(StatDefinition def)
    {
        if (!_defs.ContainsKey(def.Id))
        {
            throw new InvalidOperationException($"数値の ID '{def.Id}' は登録されていない。");
        }

        _defs[def.Id] = def;
    }
}
