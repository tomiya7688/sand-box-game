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
    /// <summary>直前に取り消した単位をやり直した。</summary>
    Redone,
    /// <summary>取り消せる記録が無い。</summary>
    NothingToUndo,
    /// <summary>やり直せる記録が無い。</summary>
    NothingToRedo,
    /// <summary>現在の値が記録の値（取り消しは後の値、やり直しは前の値）と違うセルがある。何も変えていない。</summary>
    Blocked,
    /// <summary>単位の中に未読み込みのチャンクのセルがある。何も変えていない。単位は残す。</summary>
    ChunkNotLoaded,
}

/// <summary>Undo / Redo の結果。Cells は Blocked / ChunkNotLoaded のときの対象セル。</summary>
public sealed record UndoOutcome(UndoStatus Status, IReadOnlyList<WorldPos> Cells)
{
    /// <summary>画面に出す一文。redo はやり直しの結果かどうか。</summary>
    public string Describe(bool redo)
    {
        string refused = redo ? "やり直せません" : "戻せません";
        return Status switch
        {
            UndoStatus.Undone => "元に戻しました",
            UndoStatus.Redone => "やり直しました",
            UndoStatus.NothingToUndo => "戻せるものがありません",
            UndoStatus.NothingToRedo => "やり直せるものがありません",
            UndoStatus.Blocked => $"{refused}: 後から変わったブロックがあります（{Cells.Count} 個）",
            UndoStatus.ChunkNotLoaded => $"{refused}: 未読み込みのチャンクがあります",
            _ => refused,
        };
    }
}

/// <summary>
/// プレイヤーの操作を単位ごとに記録し、直前の単位を取り消す・やり直す。
/// 取り消した単位は、次の単位が履歴に入るまでやり直せる。履歴はメモリだけに持ち、保存しても消えない。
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

    // 取り消した単位（末尾が次にやり直す単位）。件数とセル数の合計は、_units と合わせて上限を超えない（新しい単位が入ると消えるため）。
    private readonly List<RedoUnit> _redo = new();

    // 開いている単位のセル。同じ座標の後の書き込みは、最初の Before と最後の After を残す。
    private Dictionary<WorldPos, CellChange>? _open;
    private string _openDescription = "";

    // 順序を数える。BeginUnit のたびと、移動を覚える NoteMovedSource / NoteMovedDestination のたびに進む。
    // 単位は終わりの順序（EndSeq）を持つ。単位の終わりの後に MoveBlocks で動いた座標のうち、その単位が変えたセルは、取り消しを Blocked で止める。
    private long _clock;
    private readonly Dictionary<WorldPos, long> _movedAt = new();

    // 履歴の単位が変えたセルの座標と、その単位数。移動はこの座標だけ覚えるので、_movedAt は _totalCells（<= MaxCells）を超えない（Issue #103）。
    private readonly Dictionary<WorldPos, int> _cellRefs = new();

    // 開いている単位の移動で _movedAt を書き換える前の値（無ければ null）。取り消しで戻す。
    private Dictionary<WorldPos, long?> _openMovedBefore = new();

    // 開いている単位の移動（元, 先）を起きた順に覚える。巻き戻しで容器の中身を元の位置へ戻すのに使う（Issue #369）。
    private readonly List<(WorldPos From, WorldPos To)> _openMoves = new();
    private WorldPos _moveSource;

    private readonly record struct StoredUnit(UndoRecord Record, long EndSeq, Dictionary<WorldPos, long?> MovedBefore);

    // Forward は、やり直しで RestoreCell に渡す変更（Before = やり直して書く値、After = 取り消し直後のはずの値）。
    private readonly record struct RedoUnit(StoredUnit Unit, CellChange[] Forward, long UndoSeq);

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

    /// <summary>やり直せる単位の数。</summary>
    public int RedoCount => _redo.Count;

    /// <summary>取り消せる単位の変更セルの合計（やり直し待ちは含まない）。</summary>
    public int TotalCells => _totalCells;

    /// <summary>直前の単位が変更セル数の上限を超えて履歴に入らなかったときの警告。それ以外は null。</summary>
    public string? LastWarning { get; private set; }

    public void BeginUnit(string description)
    {
        if (_open is not null) throw new InvalidOperationException("単位が既に開いている。");
        LastWarning = null;
        _open = new Dictionary<WorldPos, CellChange>();
        _openDescription = description;
        _openMovedBefore = new Dictionary<WorldPos, long?>();
        _openMoves.Clear();
        _clock++;
    }

    /// <summary>
    /// 開いている単位を閉じる。空なら入れず、上限を超えるなら入れずに捨てる（古い記録は消さない）。
    /// 入れたあとで件数か合計セル数が上限を超えたら、古い単位から捨てる。
    /// </summary>
    public UndoEndResult EndUnit()
    {
        if (_open is null) throw new InvalidOperationException("開いている単位が無い。");
        var cells = _open.Values.ToArray();
        string description = _openDescription;
        _open = null;
        _openDescription = "";

        if (cells.Length == 0)
        {
            // 変わったセルが無い単位は履歴に入らないので、その中の移動の記録も単位の前へ戻す。
            // 戻さないと、前の記録のセルが「後から動かされた」扱いになり、取り消しを Blocked で止める。
            RestoreMovedBefore(_openMovedBefore, _clock);
            return UndoEndResult.Empty;
        }
        if (cells.Length > _maxCells)
        {
            LastWarning = $"一度に変えられる数（{_maxCells} 個）を超えたため、この操作は取り消し履歴に残りません";
            return UndoEndResult.Rejected;
        }

        // 新しい操作が入ったら、取り消した単位はやり直せない。
        foreach (var r in _redo)
            Forget(r.Unit.Record.Changes);
        _redo.Clear();

        _units.Add(new StoredUnit(new UndoRecord(description, cells), _clock, _openMovedBefore));
        _totalCells += cells.Length;
        foreach (var c in cells)
            _cellRefs[c.Pos] = _cellRefs.GetValueOrDefault(c.Pos) + 1;
        while (_units.Count > _maxUnits || _totalCells > _maxCells)
            EvictOldest();
        return UndoEndResult.Kept;
    }

    private void EvictOldest()
    {
        var changes = _units[0].Record.Changes;
        _totalCells -= changes.Count;
        _units.RemoveAt(0);
        Forget(changes);
    }

    // 外した単位の座標の参照を減らす。どの単位にも残らない座標は、移動の記録も消す。
    private void Forget(IReadOnlyList<CellChange> changes)
    {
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
    public T RunUnit<T>(string description, Func<T> body) => RunUnit(description, body, out _);

    /// <summary>
    /// RunUnit と同じ。EndUnit の結果を result で返す。上限を超えた単位は Rejected だが、文字列版はセルを取り消さない（ロールバックしない。呼び出し元はロールバックを前提にしてはいけない）。
    /// </summary>
    public T RunUnit<T>(string description, Func<T> body, out UndoEndResult result)
    {
        ArgumentNullException.ThrowIfNull(body);
        BeginUnit(description);
        T value;
        try
        {
            value = body();
        }
        catch
        {
            EndUnit();
            throw;
        }
        result = EndUnit();
        return value;
    }

    /// <summary>RunUnit の値を返さない版。EndUnit の結果を返す（Rejected でもセルは取り消さない）。</summary>
    public UndoEndResult RunUnit(string description, Action body)
    {
        ArgumentNullException.ThrowIfNull(body);
        RunUnit(description, () => { body(); return 0; }, out var result);
        return result;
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
            // 中身のある容器は別のブロックに書き換えられないので、移動した中身を預かり、ブロックを戻してから元の位置へ戻す（Issue #369）。
            var held = DetachMovedContents(world);
            foreach (var c in cells)
                world.RestoreCell(c);
            foreach (var (pos, items) in held)
                world.Containers.Attach(pos, items);
            RestoreMovedBefore(_openMovedBefore, _clock);
        }
        return result;
    }

    // この単位で動いたブロックの中身を今の位置から外し、(単位の前の位置, 中身) の組にして返す。
    private List<(WorldPos Pos, Dictionary<string, int> Items)> DetachMovedContents(World world)
    {
        var originByCurrent = new Dictionary<WorldPos, WorldPos>();
        foreach (var (from, to) in _openMoves)
        {
            var origin = originByCurrent.Remove(from, out var o) ? o : from;
            originByCurrent[to] = origin;
        }

        var held = new List<(WorldPos, Dictionary<string, int>)>();
        foreach (var (current, origin) in originByCurrent)
            if (world.Containers.Detach(current) is { } items)
                held.Add((origin, items));
        return held;
    }

    /// <summary>
    /// World.MoveBlocks の動きの元について呼ばれる。動かす前の値（id・向き・状態）を単位の差分に入れ、
    /// 取り消しで元の値へ戻せるようにする（元は動いた後に空になるので、除外はしない）。
    /// 履歴の単位が変えたセルでない座標は、後の取り消しの判定に使わないので覚えない。
    /// </summary>
    public void NoteMovedSource(WorldPos pos, ushort id, Facing? facing, BlockBehaviorState? state)
    {
        _moveSource = pos;
        Merge(pos, id, facing, 0, null, state);
        MarkMoved(pos);
    }

    /// <summary>
    /// World.MoveBlocks の動きの先について呼ばれる。動く前の値（before）と動いた後の値を差分に入れる。
    /// 先も取り消しで単位の前の値へ戻す（Issue #372。戻さないと、単位の前のブロックが戻らない、または複製される）。
    /// </summary>
    public void NoteMovedDestination(WorldPos pos, ushort beforeId, Facing? beforeFacing, BlockBehaviorState? beforeState,
        ushort id, Facing? facing)
    {
        if (_open is not null) _openMoves.Add((_moveSource, pos));
        Merge(pos, beforeId, beforeFacing, id, facing, beforeState);
        MarkMoved(pos);
    }

    private void MarkMoved(WorldPos pos)
    {
        if (!_cellRefs.ContainsKey(pos)) return;
        if (_open is not null) _openMovedBefore.TryAdd(pos, _movedAt.TryGetValue(pos, out var t) ? t : null);
        _movedAt[pos] = ++_clock;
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
    }

    // 単位の差分へ 1 回の変化を重ねる。
    private void Merge(WorldPos pos, ushort beforeId, Facing? beforeFacing, ushort afterId, Facing? afterFacing,
        BlockBehaviorState? beforeState)
    {
        if (_open is null) return;
        if (beforeId == afterId && beforeFacing == afterFacing) return;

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
    /// 未読み込みチャンクのセルがあるとき、または現在の値が記録の後の値と違うセルがあるときは、何も変えずに止める（単位は残す）。
    /// </summary>
    public UndoOutcome Undo(World world)
    {
        if (_open is not null) throw new InvalidOperationException("単位が開いている間は取り消せない。");
        if (_units.Count == 0) return new UndoOutcome(UndoStatus.NothingToUndo, Array.Empty<WorldPos>());

        var stored = _units[^1];
        var unit = stored.Record;

        var own = unit.Changes;

        var unloaded = own
            .Where(c => world.GetChunk(c.Pos.Chunk) is not { ReadOnly: false })
            .Select(c => c.Pos)
            .ToList();
        if (unloaded.Count > 0) return new UndoOutcome(UndoStatus.ChunkNotLoaded, unloaded);

        // 単位の終わり（EndSeq）の後に MoveBlocks で動いたセルは、値が同じでも記録が当てにならないので止める。
        // 中身のある容器は、ブロックを戻すと中身が消えるので止める（容器の中身は記録の対象外。#69）。
        var changed = own
            .Where(c => world.GetBlock(c.Pos) != c.AfterId
                     || world.GetFacing(c.Pos) != c.AfterFacing
                     || MovedAfter(c.Pos, stored.EndSeq)
                     || (world.GetBlock(c.Pos) != c.BeforeId && !world.Containers.IsEmpty(c.Pos)))
            .Select(c => c.Pos)
            .ToList();
        if (changed.Count > 0) return new UndoOutcome(UndoStatus.Blocked, changed);

        // 取り消しの書き込みは単位の外で行うので、記録されない。
        // やり直しで同じ値に戻せるように、書く前の向きと動きの状態を覚える。
        var forward = new CellChange[own.Count];
        for (int i = 0; i < own.Count; i++)
        {
            var c = own[i];
            var chunk = world.GetChunk(c.Pos.Chunk)!;
            var facing = chunk.GetFacing(c.Pos.LocalX, c.Pos.Y, c.Pos.LocalZ);
            var state = chunk.GetBehaviorState(c.Pos.LocalX, c.Pos.Y, c.Pos.LocalZ);
            world.RestoreCell(c);
            forward[i] = new CellChange(c.Pos, c.AfterId, facing, c.BeforeId, world.GetFacing(c.Pos), state);
        }

        // 座標の参照は残す（やり直し待ちのセルも、後から動かされたかを覚える）。
        _units.RemoveAt(_units.Count - 1);
        _totalCells -= own.Count;
        // この単位の移動は無かったことになるので、移動の記録を単位の前へ戻す。
        RestoreMovedBefore(stored.MovedBefore, stored.EndSeq);
        _redo.Add(new RedoUnit(stored, forward, ++_clock));
        return new UndoOutcome(UndoStatus.Undone, Array.Empty<WorldPos>());
    }

    /// <summary>
    /// 直前に取り消した単位をやり直す。
    /// 止める条件は Undo と同じ（未読み込みチャンク、取り消した後に変わったか動かされたセル）。止めたときは何も変えず、単位は残す。
    /// </summary>
    public UndoOutcome Redo(World world)
    {
        if (_open is not null) throw new InvalidOperationException("単位が開いている間はやり直せない。");
        if (_redo.Count == 0) return new UndoOutcome(UndoStatus.NothingToRedo, Array.Empty<WorldPos>());

        var (stored, forward, undoSeq) = _redo[^1];

        var unloaded = forward
            .Where(c => world.GetChunk(c.Pos.Chunk) is not { ReadOnly: false })
            .Select(c => c.Pos)
            .ToList();
        if (unloaded.Count > 0) return new UndoOutcome(UndoStatus.ChunkNotLoaded, unloaded);

        var changed = forward
            .Where(c => world.GetBlock(c.Pos) != c.AfterId
                     || world.GetFacing(c.Pos) != c.AfterFacing
                     || MovedAfter(c.Pos, undoSeq))
            .Select(c => c.Pos)
            .ToList();
        if (changed.Count > 0) return new UndoOutcome(UndoStatus.Blocked, changed);

        foreach (var c in forward)
            world.RestoreCell(c);

        // 単位の中の移動も、もう一度起きたことにする（前の単位の取り消しの判定に使う）。
        var movedBefore = new Dictionary<WorldPos, long?>();
        foreach (var pos in stored.MovedBefore.Keys)
        {
            if (!_cellRefs.ContainsKey(pos)) continue;
            movedBefore[pos] = _movedAt.TryGetValue(pos, out var t) ? t : null;
            _movedAt[pos] = ++_clock;
        }

        _redo.RemoveAt(_redo.Count - 1);
        _units.Add(new StoredUnit(stored.Record, ++_clock, movedBefore));
        _totalCells += forward.Length;
        return new UndoOutcome(UndoStatus.Redone, Array.Empty<WorldPos>());
    }

    // 無かったことにした単位の移動の記録を、単位の前の値へ戻す。単位の終わり（endSeq）より後の移動は今も有効なので残す。
    private void RestoreMovedBefore(Dictionary<WorldPos, long?> movedBefore, long endSeq)
    {
        foreach (var (pos, before) in movedBefore)
        {
            if (MovedAfter(pos, endSeq)) continue;
            if (before is { } t && _cellRefs.ContainsKey(pos)) _movedAt[pos] = t;
            else _movedAt.Remove(pos);
        }
    }

    private bool MovedAfter(WorldPos pos, long endSeq) =>
        _movedAt.TryGetValue(pos, out var t) && t > endSeq;
}
