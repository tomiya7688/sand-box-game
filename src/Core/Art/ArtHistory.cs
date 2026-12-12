namespace SandBox.Core.Art;

// 編集履歴（スナップショットの 2 本の積み）。上限を超えたら一番古いものを捨てる。
internal sealed class ArtHistory
{
    // 取り消せる履歴の上限。
    internal const int Limit = 50;

    // 取り消し用（末尾が最新）。
    private readonly List<ArtSnapshot> _undo = new();

    // やり直し用（末尾が最新）。
    private readonly List<ArtSnapshot> _redo = new();

    // 取り消せる件数。
    internal int UndoCount => _undo.Count;

    // やり直せる件数。
    internal int RedoCount => _redo.Count;

    // 編集前の状態を積む。上限を超えたら一番古いものを捨て、やり直しは空にする。
    internal void Record(ArtSnapshot before)
    {
        _undo.Add(before);
        TrimUndo();
        _redo.Clear();
    }

    // 取り消す。空なら null。あれば current をやり直しに積んで、戻す先を返す。
    internal ArtSnapshot? PopUndo(ArtSnapshot current)
    {
        if (_undo.Count == 0)
        {
            return null;
        }

        ArtSnapshot target = _undo[^1];
        _undo.RemoveAt(_undo.Count - 1);
        _redo.Add(current);
        return target;
    }

    // やり直す。空なら null。あれば current を取り消しに積んで、戻す先を返す。上限を適用する。
    internal ArtSnapshot? PopRedo(ArtSnapshot current)
    {
        if (_redo.Count == 0)
        {
            return null;
        }

        ArtSnapshot target = _redo[^1];
        _redo.RemoveAt(_redo.Count - 1);
        _undo.Add(current);
        TrimUndo();
        return target;
    }

    // 取り消し側を上限以内にする。
    private void TrimUndo()
    {
        while (_undo.Count > Limit)
        {
            _undo.RemoveAt(0);
        }
    }
}
