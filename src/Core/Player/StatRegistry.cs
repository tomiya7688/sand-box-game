namespace SandBox.Core;

/// <summary>
/// 数値（stat）の定義の登録簿。ID は序数で比較する。
/// 参照する側は、名前空間の無い短い名前（"hunger"）も使える（<see cref="TryResolve"/>）。
/// <see cref="Register"/> は同じ ID の二重登録で <see cref="InvalidOperationException"/>、<see cref="Replace"/> は未登録の ID で <see cref="InvalidOperationException"/>。
/// </summary>
public class StatRegistry
{
    private readonly Dictionary<string, StatDefinition> _defs = new(StringComparer.Ordinal);
    // 登録順の ID。短い名前が重なるときは、先に登録した定義（先に読んだ mod）を指す。
    private readonly List<string> _order = new();

    /// <summary>
    /// mod の定義を持たない呼び出し元（主にテスト）が使う体力と空腹。ゲーム本体は mods の JSON を使う。
    /// 値は mods/base/stats と同じにする（テストで一致を確かめる）。
    /// </summary>
    public static StatRegistry BuiltIn()
    {
        var defs = new StatRegistry();
        defs.Register(new StatDefinition("builtin:health", "体力", 0, PlayerState.MaxHealthValue, PlayerState.InitialHealth,
            new StatChange[]
            {
                new(PlayerState.HealthTicksPerPoint, 1, new StatCondition("hunger", PlayerState.RegenHungerThreshold, null)),
                new(PlayerState.HealthTicksPerPoint, -1, new StatCondition("hunger", null, 0)),
            },
            PlayerState.RespawnDelayTicks));
        defs.Register(new StatDefinition("builtin:hunger", "空腹", 0, PlayerState.MaxHungerValue, PlayerState.InitialHunger,
            new StatChange[] { new(PlayerState.HungerTicksPerPoint, -1, null) }, null));
        return defs;
    }

    /// <summary>
    /// 名前から定義を取り出す。ID が一致すればその定義。名前空間の無い名前は、その名前を持つ最初に登録した定義。
    /// </summary>
    public bool TryResolve(string name, out StatDefinition def)
    {
        if (_defs.TryGetValue(name, out def!)) return true;
        if (name.Contains(':')) return false;
        foreach (var id in _order)
        {
            if (id.AsSpan(id.IndexOf(':') + 1).SequenceEqual(name))
            {
                def = _defs[id];
                return true;
            }
        }
        return false;
    }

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
        _order.Add(def.Id);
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
