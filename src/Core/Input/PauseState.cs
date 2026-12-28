namespace SandBox.Core;

/// <summary>
/// Esc で開く・閉じるポーズメニューの状態。Godot 非依存。
/// 取り込み中の Esc はポーズを開き、ポーズ中の Esc はポーズを閉じて取り込みに戻す。
/// アートエディタが開いている間の Esc は無視する。
/// </summary>
public sealed class PauseState
{
    /// <summary>ポーズメニューが開いているなら true。</summary>
    public bool Paused { get; private set; }

    /// <summary>アートエディタが開いているなら true。</summary>
    public bool Editing { get; private set; }

    /// <summary>今のマウス状態。ポーズ中とエディタ表示中は表示、それ以外は取り込み。</summary>
    public MouseCaptureMode Mode => Paused || Editing ? MouseCaptureMode.Visible : MouseCaptureMode.Captured;

    /// <summary>Esc を押したときの処理。エディタが開いている間は何もしない。</summary>
    public void Escape()
    {
        if (Editing) return;
        Paused = !Paused;
    }

    /// <summary>エディタの開閉を切り替える。開くときはポーズも閉じる。閉じるとプレイに戻るので取り込み。</summary>
    public void SetEditing(bool editing)
    {
        if (editing == Editing) return;
        Editing = editing;
        if (editing) Paused = false;
    }
}
