namespace SandBox.Core;

/// <summary>アイテムIDと定義を対応させるレジストリ。IDは登録順に 0 から振る。</summary>
public class ItemRegistry
{
    private readonly List<ItemDefinition> _definitions = new();
    private readonly Dictionary<string, ushort> _idsByName = new();

    /// <summary>登録済みアイテム数。</summary>
    public int Count => _definitions.Count;

    /// <summary>定義を登録し、登録順に振ったIDを返す。</summary>
    public ushort Register(ItemDefinition def)
    {
        if (_idsByName.ContainsKey(def.Name))
            throw new InvalidOperationException($"アイテム名が重複しています: {def.Name}");
        if (_definitions.Count > ushort.MaxValue)
            throw new InvalidOperationException("アイテム ID の上限を超えました。");

        var id = (ushort)_definitions.Count;
        _definitions.Add(def);
        _idsByName[def.Name] = id;
        return id;
    }

    /// <summary>名前からIDを引く。未登録なら例外。</summary>
    public ushort IdOf(string name) =>
        _idsByName.TryGetValue(name, out var id)
            ? id
            : throw new InvalidOperationException($"未登録のアイテム名です: {name}");

    /// <summary>名前からIDを引く。未登録なら false。</summary>
    public bool TryIdOf(string name, out ushort id) => _idsByName.TryGetValue(name, out id);

    /// <summary>IDから定義を引く。範囲外の ID は ArgumentOutOfRangeException（ParamName は id）。</summary>
    public ItemDefinition Get(ushort id)
    {
        if (id >= _definitions.Count)
            throw new ArgumentOutOfRangeException(nameof(id), id, $"範囲外のアイテム ID です: {id}（登録数 {_definitions.Count}）");
        return _definitions[id];
    }
}
