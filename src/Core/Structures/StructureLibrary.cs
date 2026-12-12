namespace SandBox.Core;

/// <summary>構造物テンプレートの一覧。プレイヤーのもの（差し替え可）と mod のもの（読み取り専用）を持つ。</summary>
public sealed class StructureLibrary
{
    private List<StructureEntry> _player = new();
    private readonly List<StructureEntry> _mods = new();

    /// <summary>プレイヤーのテンプレート（名前順）、続いて mod（mod 名、名前の順）。呼び出しごとに同じ順。</summary>
    public IReadOnlyList<StructureEntry> Entries =>
        _player.OrderBy(e => e.Id, StringComparer.Ordinal)
            .Concat(_mods.OrderBy(e => ModPart(e.Id), StringComparer.Ordinal).ThenBy(e => NamePart(e.Id), StringComparer.Ordinal))
            .ToList();

    /// <summary>識別名が既にあれば false。</summary>
    public bool AddMod(StructureEntry entry)
    {
        ArgumentNullException.ThrowIfNull(entry);
        if (_player.Any(e => e.Id == entry.Id) || _mods.Any(e => e.Id == entry.Id)) return false;
        _mods.Add(entry);
        return true;
    }

    /// <summary>プレイヤー側の全件を置き換える。</summary>
    public void SetPlayer(IEnumerable<StructureEntry> entries)
    {
        ArgumentNullException.ThrowIfNull(entries);
        _player = entries.ToList();
    }

    /// <summary>store を読み直し、プレイヤー側の一覧を置き換える。mod 側は変えない。警告は report へ。</summary>
    public void RefreshPlayer(StructureStore store, BlockRegistry registry, LoadReport report, DateTime? now = null)
    {
        ArgumentNullException.ThrowIfNull(store);
        ArgumentNullException.ThrowIfNull(registry);
        ArgumentNullException.ThrowIfNull(report);
        SetPlayer(store.LoadAll(registry, report, now));
    }

    public bool TryGet(string id, out StructureEntry entry)
    {
        var found = _player.Concat(_mods).FirstOrDefault(e => e.Id == id);
        entry = found!;
        return found is not null;
    }

    private static string ModPart(string id) { var i = id.IndexOf(':'); return i < 0 ? id : id[..i]; }
    private static string NamePart(string id) { var i = id.IndexOf(':'); return i < 0 ? "" : id[(i + 1)..]; }
}
