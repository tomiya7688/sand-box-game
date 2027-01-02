namespace SandBox.Core;

/// <summary>保存済みチャンクがあればそれを返し、無い・壊れている場合はフォールバック生成器で作る。</summary>
public sealed class PersistentWorldGenerator : IWorldGenerator
{
    /// <summary>
    /// 未取り出しの警告を溜めておく最大件数。
    /// 呼び出し側が DrainWarnings を呼ばない間にメモリが増え続けないよう、上限を 100 件とする。
    /// 上限を超えた警告は捨て、捨てた件数だけを数えて、次の DrainWarnings で要約1行として返す。
    /// また、未取り出しの警告と全く同じ文面の警告は重複として捨てる（同じ破損チャンクの再読み込みなど）。
    /// </summary>
    public const int MaxPendingWarnings = 100;

    private readonly WorldSaveService _save;
    private readonly BlockRegistry _registry;
    private readonly IWorldGenerator _fallback;
    private readonly List<string> _warnings = new();
    private readonly HashSet<string> _pendingSet = new();
    private int _droppedCount;

    public PersistentWorldGenerator(WorldSaveService save, BlockRegistry registry, IWorldGenerator fallback)
    {
        _save = save;
        _registry = registry;
        _fallback = fallback;
    }

    /// <summary>まだ取り出していない警告（破損ファイル・未登録ブロックなど）。最大 MaxPendingWarnings 件。</summary>
    public IReadOnlyList<string> Warnings => _warnings;

    /// <summary>
    /// 溜まっている警告を返し、内部の一覧を空にする。呼び出し側がログへ出す。
    /// 上限超過で捨てた警告があれば、その件数を末尾の1行で知らせる。
    /// </summary>
    public IReadOnlyList<string> DrainWarnings()
    {
        if (_warnings.Count == 0 && _droppedCount == 0) return Array.Empty<string>();
        var result = new List<string>(_warnings);
        if (_droppedCount > 0)
            result.Add($"警告が多すぎるため、他 {_droppedCount} 件の警告を省略した。");
        _warnings.Clear();
        _pendingSet.Clear();
        _droppedCount = 0;
        return result;
    }

    /// <summary>生成器の外で出た警告（メッシュ化など）を、読み込みの警告と同じ一覧に入れる（Issue #72）。</summary>
    public void ReportWarnings(IEnumerable<string> messages)
    {
        foreach (var m in messages) AddWarning(m);
    }

    private void AddWarning(string message)
    {
        // 同じ文面が未取り出しで残っていれば捨てる
        if (_pendingSet.Contains(message)) return;
        if (_warnings.Count >= MaxPendingWarnings)
        {
            _droppedCount++;
            return;
        }
        _warnings.Add(message);
        _pendingSet.Add(message);
    }

    public Chunk Generate(ChunkPos pos, long seed)
    {
        LoadResult result;
        var unreadable = false;
        try
        {
            result = _save.LoadChunk(pos, _registry);
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            // 一時的なロックなどで読めなかっただけなので、破損扱いにしない（ファイルは触らない）。
            // 警告を 1 件残して、破損時と同じくフォールバックで返す（SaveDirty は false のまま）
            AddWarning($"チャンク {pos} のファイルを読めなかったため、メモリ上で再生成した（読み取り専用。編集は拒否し、ファイルは変更しない）。");
            unreadable = true;
            result = new LoadResult(null, Array.Empty<string>(), false);
        }
        foreach (var w in result.Warnings) AddWarning(w);
        if (result.Chunk != null && !result.Corrupt) return result.Chunk;

        if (result.Corrupt)
            AddWarning($"チャンク {pos} のファイルが破損しているため、メモリ上で再生成した（ファイルは変更しない）。");
        var generated = _fallback.Generate(pos, seed);
        // 生成は決定論的なので、生成しただけのチャンクは保存しない（R37）。
        // 破損時も同様で、プレイヤーが編集するまでファイルは置き換わらない
        generated.SaveDirty = false;
        generated.ReadOnly = unreadable;
        return generated;
    }
}
