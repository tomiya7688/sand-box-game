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

    // 順序を数える。BeginUnit のたびと、移動を覚える NoteMoved のたびに進む。
    // 単位は終わりの順序（EndSeq）を持つ。単位の終わりの後に MoveBlocks で動いた座標のうち、その単位が変えたセルは、取り消しを Blocked で止める。
    private long _clock;
    private readonly Dictionary<WorldPos, long> _movedAt = new();

    // 履歴の単位が変えたセルの座標と、その単位数。移動はこの座標だけ覚えるので、_movedAt は _totalCells（<= MaxCells）を超えない（Issue #103）。
    private readonly Dictionary<WorldPos, int> _cellRefs = new();

    // 開いている単位の中で MoveBlocks が動かした座標。単位の取り消しは、これらを検査も復元もしない。
    private HashSet<WorldPos> _openMoved = new();

    // 開いている単位の中で SetBlock が置いたブロックが、今ある座標。単位の前から在るブロックは入らない。
    private HashSet<WorldPos> _openPlaced = new();
    // NoteMovedSource で覚え、直後の NoteMovedDestination で使う。動かしているブロックが単位の中で置いたものなら true。
    private bool _movingPlaced;

    private readonly record struct StoredUnit(UndoRecord Record, long EndSeq, IReadOnlySet<WorldPos> Moved);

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
        _clock++;
        _openMoved = new HashSet<WorldPos>();
        _openPlaced = new HashSet<WorldPos>();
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

        _units.Add(new StoredUnit(new UndoRecord(description, cells), _clock, moved));
        _totalCells += cells.Length;
        foreach (var c in cells)
            _cellRefs[c.Pos] = _cellRefs.GetValueOrDefault(c.Pos) + 1;
        while (_units.Count > _maxUnits || _totalCells > _maxCells)
            EvictOldest();
        return UndoEndResult.Kept;
    }

    private void EvictOldest() => RemoveUnit(0);

    // 単位を 1 件外す。どの単位にも残らない座標は、移動の記録も消す。
    private void RemoveUnit(int index)
    {
        var changes = _units[index].Record.Changes;
        _totalCells -= changes.Count;
        _units.RemoveAt(index);
        foreach (var c in changes)
        {
            if (--_cellRefs[c.Pos] > 0) continue;
            _cellRefs.Remove(c.Pos);
            _movedAt.Remove(c.Pos);
        }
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
    /// 履歴の単位が変えたセルでない座標は、後の取り消しの判定に使わないので覚えない。
    /// </summary>
    public void NoteMoved(WorldPos pos)
    {
        // 開いている単位の中の移動は、その単位だけの除外にする（後で取り消す単位の判定には使わない）。
        if (_open is not null) _openMoved.Add(pos);
        if (_cellRefs.ContainsKey(pos)) _movedAt[pos] = ++_clock;
    }

    /// <summary>
    /// World.MoveBlocks の動きの元について呼ばれる。動かす前の値（id・向き・状態）を単位の差分に入れ、
    /// 取り消しで元の値へ戻せるようにする（元は動いた後に空になるので、除外はしない）。
    /// </summary>
    public void NoteMovedSource(WorldPos pos, ushort id, Facing? facing, BlockBehaviorState? state)
    {
        _movingPlaced = _openPlaced.Remove(pos);
        Merge(pos, id, facing, 0, null, state);
        if (_cellRefs.ContainsKey(pos)) _movedAt[pos] = ++_clock;
    }

    /// <summary>
    /// World.MoveBlocks の動きの先について呼ばれる。動く前の値（before）と動いた後の値を差分に入れる。
    /// 単位の前から在るブロックを動かしたときは、先も取り消しで戻す（戻さないと、元に戻るブロックが複製される）。
    /// 単位の中で置いたブロックを動かしたときは、先の座標を除外する（同じ単位で置き直されても、動いた後の値を「動く前」として覚えない）。
    /// </summary>
    public void NoteMovedDestination(WorldPos pos, ushort beforeId, Facing? beforeFacing, BlockBehaviorState? beforeState,
        ushort id, Facing? facing)
    {
        Merge(pos, beforeId, beforeFacing, id, facing, beforeState);
        if (_movingPlaced)
        {
            _openPlaced.Add(pos);
            NoteMoved(pos);
        }
        else
        {
            _openPlaced.Remove(pos);
            if (_cellRefs.ContainsKey(pos)) _movedAt[pos] = ++_clock;
        }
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

        Merge(pos, beforeId, beforeFacing, afterId, afterFacing, beforeState);

        // 向きだけの変更は、ブロックの出どころを変えない。差分から消えた座標は、単位の前のブロックに戻っている。
        if (afterId == 0 || !_open.ContainsKey(pos)) _openPlaced.Remove(pos);
        else if (beforeId != afterId) _openPlaced.Add(pos);
    }

    // 単位の差分へ 1 回の変化を重ねる。
    private void Merge(WorldPos pos, ushort beforeId, Facing? beforeFacing, ushort afterId, Facing? afterFacing,
        BlockBehaviorState? beforeState)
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

        RemoveUnit(_units.Count - 1);
        return new UndoOutcome(UndoStatus.Undone, Array.Empty<WorldPos>());
    }

    private bool MovedAfter(WorldPos pos, long endSeq) =>
        _movedAt.TryGetValue(pos, out var t) && t > endSeq;
}
