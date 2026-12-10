namespace SandBox.Core;

/// <summary>行動定義（状態機械）の ID 引きレジストリ。</summary>
public class BehaviorRegistry
{
    private readonly Dictionary<string, BehaviorDefinition> _byId = new();

    public int Count => _byId.Count;

    /// <summary>登録する。ID が重複していれば例外。</summary>
    public void Register(BehaviorDefinition def)
    {
        if (!_byId.TryAdd(def.Id, def))
            throw new InvalidOperationException($"行動定義の ID が重複しています: {def.Id}");
    }

    public bool TryGet(string id, out BehaviorDefinition def) => _byId.TryGetValue(id, out def!);

    /// <summary>未登録なら例外。</summary>
    public BehaviorDefinition Get(string id) =>
        _byId.TryGetValue(id, out var def)
            ? def
            : throw new InvalidOperationException($"未登録の行動定義です: {id}");
}
