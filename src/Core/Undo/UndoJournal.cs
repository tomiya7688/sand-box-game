namespace SandBox.Core;

/// <summary>EndUnit の結果。</summary>
public enum UndoEndResult
{
    /// <summary>履歴に入れた。</summary>
    Kept,
    /// <summary>1 セルも変わらなかったので入れなかった。</summary>
    Empty,
    /// <summary>変更セル数の上限を超えたので入れなかった（捨てた記録は無い）。</summary>
    Rejected,
}

/// <summary>Undo の結果の種類。</summary>
public enum UndoStatus
{
    /// <summary>直前の単位を元に戻した。</summary>
    Undone,
    /// <summary>取り消せる記録が無い。</summary>
    NothingToUndo,
    /// <summary>現在の値が記録の後の値と違うセルがある。何も変えていない。</summary>
    Blocked,
    /// <summary>単位の中に未読込のチャンクのセルがある。何も変えていない。単位は残す。</summary>
    ChunkNotLoaded,
}

/// <summary>Undo の結果。Cells は Blocked / ChunkNotLoaded のときの対象セル。</summary>
public sealed record UndoOutcome(UndoStatus Status, IReadOnlyList<WorldPos> Cells);

/// <summary>
/// プレイヤーの操作を単位ごとに記録し、直前の単位を取り消す。
/// BeginUnit と EndUnit で囲んだ間の World.SetBlock だけを記録する（単位の外の書き込みは記録しない）。
/// 上限は件数（MaxUnits）と、履歴全体の変更セル数（MaxCells）の両方。古い単位から捨てる。
/// </summary>
public sealed class UndoJournal
{
    /// <summary>履歴の件数の上限。</summary>
    public const int MaxUnits = 200;

    /// <summary>履歴全体の変更セル数の上限（約 5 MB 相当）。</summary>
    public const int MaxCells = 200_000;

    private readonly int _maxUnits;
    private readonly int _maxCells;
    private readonly List<StoredUnit> _units = new();
    private int _totalCells;

    // 開いている単位のセル。同じ座標の後の書き込みは、最初の Before と最後の After を残す。
    private Dictionary<WorldPos, CellChange>? _open;
    private string _openDescription = "";

    // 順序を数える。BeginUnit のたびと、取り消せる単位か開いている単位があるときの NoteMoved のたびに進む。
    // 単位は終わりの順序（EndSeq）を持つ。単位の終わりの後に MoveBlocks で動いた座標のうち、その単位が変えたセルは、取り消しを Blocked で止める。
    private long _clock;
    private long _openBeginSeq;
    private readonly Dictionary<WorldPos, long> _movedAt = new();

    // 開いている単位の中で MoveBlocks が動かした座標。単位の取り消しは、これらを検査も復元もしない。
    private HashSet<WorldPos> _openMoved = new();

    private readonly record struct StoredUnit(UndoRecord Record, long BeginSeq, long EndSeq, IReadOnlySet<WorldPos> Moved);

    public UndoJournal(int maxUnits = MaxUnits, int maxCells = MaxCells)
    {
        if (maxUnits < 1) throw new ArgumentOutOfRangeException(nameof(maxUnits));
        if (maxCells < 1) throw new ArgumentOutOfRangeException(nameof(maxCells));
        _maxUnits = maxUnits;
        _maxCells = maxCells;
    }

    /// <summary>単位が開いている間は true。このときの SetBlock だけが記録される。</summary>
    public bool IsRecording => _open is not null;

    /// <summary>履歴に入っている単位の数。</summary>
    public int UnitCount => _units.Count;

    /// <summary>履歴に入っている変更セルの合計。</summary>
    public int TotalCells => _totalCells;

    public void BeginUnit(string description)
    {
        if (_open is not null) throw new InvalidOperationException("単位が既に開いている。");
        _open = new Dictionary<WorldPos, CellChange>();
        _openDescription = description;
        _openBeginSeq = ++_clock;
        _openMoved = new HashSet<WorldPos>();
    }

    /// <summary>
    /// 開いている単位を閉じる。空なら入れず、上限を超えるなら入れずに捨てる（古い記録は消さない）。
    /// 入れたあとで件数か合計セル数が上限を超えたら、古い単位から捨てる。
    /// </summary>
    public UndoEndResult EndUnit()
    {
        if (_open is null) throw new InvalidOperationException("開いている単位が無い。");
        var cells = _open.Values.ToArray();
        var moved = _openMoved;
        string description = _openDescription;
        _open = null;
        _openDescription = "";
        _openMoved = new HashSet<WorldPos>();

        if (cells.Length == 0) return UndoEndResult.Empty;
        if (cells.Length > _maxCells) return UndoEndResult.Rejected;

        _units.Add(new StoredUnit(new UndoRecord(description, cells), _openBeginSeq, _clock, moved));
        _totalCells += cells.Length;
        while (_units.Count > _maxUnits || _totalCells > _maxCells)
            EvictOldest();
        PruneMoved();
        return UndoEndResult.Kept;
    }

    // 古い単位を 1 件捨てる（EndUnit の上限超過と NoteMoved の移動記録の上限超過で共用する）。
    private void EvictOldest()
    {
        _totalCells -= _units[0].Record.Changes.Count;
        _units.RemoveAt(0);
    }

    /// <summary>
    /// 1 回の操作を単位で囲んで実行する。body が例外を投げても単位は必ず閉じる（try/finally）。
    /// 例外は呼び出し元へそのまま伝える。途中まで書かれたセルは、閉じた単位として取り消せる。
    /// </summary>
    public T RunUnit<T>(string description, Func<T> body)
    {
        ArgumentNullException.ThrowIfNull(body);
        BeginUnit(description);
        try
        {
            return body();
        }
        finally
        {
            EndUnit();
        }
    }

    /// <summary>RunUnit の値を返さない版。</summary>
    public void RunUnit(string description, Action body)
    {
        ArgumentNullException.ThrowIfNull(body);
        RunUnit(description, () => { body(); return 0; });
    }

    /// <summary>
    /// world へ書く操作を単位で囲んで実行する。上限を超えた単位は、入れずに元の値へ戻す（Issue #117）。
    /// 戻さないと、変更だけ残って次の Ctrl+Z が別の操作を戻すため。
    /// result で Rejected かどうかを呼び出し元に返す。
    /// </summary>
    public T RunUnit<T>(World world, string description, Func<T> body, out UndoEndResult result)
    {
        ArgumentNullException.ThrowIfNull(world);
        ArgumentNullException.ThrowIfNull(body);
        BeginUnit(description);
        T value;
        try
        {
            value = body();
        }
        catch
        {
            EndUnitOrRollBack(world);
            throw;
        }
        result = EndUnitOrRollBack(world);
        return value;
    }

    /// <summary>world 版 RunUnit の値を返さない版。</summary>
    public UndoEndResult RunUnit(World world, string description, Action body)
    {
        ArgumentNullException.ThrowIfNull(body);
        RunUnit(world, description, () => { body(); return 0; }, out var result);
        return result;
    }

    /// <summary>
    /// EndUnit と同じ。ただし Rejected のときは、単位の中で書いたセルを取り消す前の値へ戻す（記録の外で書く）。
    /// </summary>
    public UndoEndResult EndUnitOrRollBack(World world)
    {
        ArgumentNullException.ThrowIfNull(world);
        if (_open is null) throw new InvalidOperationException("開いている単位が無い。");
        var cells = _open.Values.ToArray();
        var result = EndUnit();
        if (result == UndoEndResult.Rejected)
        {
            foreach (var c in cells)
                world.RestoreCell(c);
        }
        return result;
    }

    /// <summary>
    /// World.MoveBlocks から、動いた元と先の座標ごとに呼ばれる（SetBlock を通らないので、ここで知らせる）。
    /// 取り消せる単位が無く、開いている単位も無いときは覚えない。
    /// </summary>
    public void NoteMoved(WorldPos pos)
    {
        // 開いている単位の中の移動は、その単位だけの除外にする（後で取り消す単位の判定には使わない）。
        if (_open is not null) _openMoved.Add(pos);
        if (_open is null && _units.Count == 0) return;
        _movedAt[pos] = ++_clock;

        // 移動の記録も、EndUnit と同じ上限（MaxCells）で古い単位から捨てる。単位が残っている間は、ここでしか減らないため（Issue #103）。
        while (_movedAt.Count > _maxCells && _units.Count > 0)
        {
            EvictOldest();
            PruneMoved();
        }
    }

    // 残っている単位（と開いている単位）の開始より前に動いた座標は、どの単位の判定にも効かないので消す。
    private void PruneMoved()
    {
        if (_units.Count == 0 && _open is null)
        {
            _movedAt.Clear();
            return;
        }
        if (_movedAt.Count == 0) return;
        long floor = _units.Count > 0 ? _units[0].BeginSeq : _openBeginSeq;
        var stale = _movedAt.Where(kv => kv.Value <= floor).Select(kv => kv.Key).ToList();
        foreach (var key in stale) _movedAt.Remove(key);
    }

    /// <summary>
    /// World.SetBlock から呼ばれる。単位が開いていなければ何もしない。
    /// 変わらない書き込みは記録しない。同じ単位で元に戻った座標は、差分から消す。
    /// </summary>
    public void Record(WorldPos pos, ushort beforeId, Facing? beforeFacing, ushort afterId, Facing? afterFacing,
        BlockBehaviorState? beforeState = null)
    {
        if (_open is null) return;
        if (beforeId == afterId && beforeFacing == afterFacing) return;

        // 移動のあとに同じ座標へ置いた記録は、除外の対象にしない（移動の前の状態だけを除外する）。
        _openMoved.Remove(pos);

        if (_open.TryGetValue(pos, out var first))
        {
            // 最初の Before は残し、After だけを更新する。
            var merged = first with { AfterId = afterId, AfterFacing = afterFacing };
            if (merged.BeforeId == merged.AfterId && merged.BeforeFacing == merged.AfterFacing)
                _open.Remove(pos);
            else
                _open[pos] = merged;
        }
        else
        {
            _open[pos] = new CellChange(pos, beforeId, beforeFacing, afterId, afterFacing, beforeState);
        }
    }

    /// <summary>
    /// 直前の単位を元に戻す。
    /// 未読込チャンクのセルがあるとき、または現在の値が記録の後の値と違うセルがあるときは、何も変えずに止める（単位は残す）。
    /// </summary>
    public UndoOutcome Undo(World world)
    {
        if (_open is not null) throw new InvalidOperationException("単位が開いている間は取り消せない。");
        if (_units.Count == 0) return new UndoOutcome(UndoStatus.NothingToUndo, Array.Empty<WorldPos>());

        var stored = _units[^1];
        var unit = stored.Record;

        // 単位の中で MoveBlocks が動かした座標は、この単位の取り消しの対象外（検査も復元もしない）。
        var own = unit.Changes.Where(c => !stored.Moved.Contains(c.Pos)).ToList();

        var unloaded = own
            .Where(c => world.GetChunk(c.Pos.Chunk) is not { ReadOnly: false })
            .Select(c => c.Pos)
            .ToList();
        if (unloaded.Count > 0) return new UndoOutcome(UndoStatus.ChunkNotLoaded, unloaded);

        // 単位の終わり（EndSeq）の後に MoveBlocks で動いたセルは、値が同じでも記録が当てにならないので止める（この単位が変えたセルのうち、単位の中で動いたものは除く）。
        var changed = own
            .Where(c => world.GetBlock(c.Pos) != c.AfterId
                     || world.GetFacing(c.Pos) != c.AfterFacing
                     || MovedAfter(c.Pos, stored.EndSeq))
            .Select(c => c.Pos)
            .ToList();
        if (changed.Count > 0) return new UndoOutcome(UndoStatus.Blocked, changed);

        // 取り消しの書き込みは単位の外で行うので、記録されない。
        foreach (var c in own)
            world.RestoreCell(c);

        _units.RemoveAt(_units.Count - 1);
        _totalCells -= unit.Changes.Count;
        PruneMoved();
        return new UndoOutcome(UndoStatus.Undone, Array.Empty<WorldPos>());
    }

    private bool MovedAfter(WorldPos pos, long endSeq) =>
        _movedAt.TryGetValue(pos, out var t) && t > endSeq;
}
