namespace SandBox.Core;

/// <summary>マウスが取り込み（Captured）か、表示（Visible）か。Godot の MouseMode に対応する。</summary>
public enum MouseCaptureMode
{
    Captured,
    Visible,
}

/// <summary>
/// プレイヤーのマウス状態の決まり。Godot 非依存。
/// Esc は表示に切り替え、もう一度 Esc で取り込みに戻す。アートエディタの開閉では、
/// 開くと表示になり、閉じると取り込みに戻す（開く前の状態は覚えない）。
/// </summary>
public sealed class MouseCaptureState
{
    /// <summary>今のマウス状態。</summary>
    public MouseCaptureMode Mode { get; private set; } = MouseCaptureMode.Captured;

    /// <summary>アートエディタが開いているなら true。</summary>
    public bool Editing { get; private set; }

    /// <summary>Esc を押したときの処理。取り込み中なら表示に、表示中なら取り込みに戻す。エディタが開いている間は何もしない。</summary>
    public void Escape()
    {
        if (Editing) return;
        Mode = Mode == MouseCaptureMode.Captured ? MouseCaptureMode.Visible : MouseCaptureMode.Captured;
    }

    /// <summary>左クリック。表示中（Esc で解放した後）なら取り込みに戻す。エディタが開いている間は何もしない。</summary>
    public void Click()
    {
        if (Editing) return;
        Mode = MouseCaptureMode.Captured;
    }

    /// <summary>エディタの開閉を切り替える。開くと表示、閉じるといつも取り込みに戻す（プレイに戻るため）。</summary>
    public void SetEditing(bool editing)
    {
        if (editing == Editing) return;
        Editing = editing;
        Mode = editing ? MouseCaptureMode.Visible : MouseCaptureMode.Captured;
    }
}
