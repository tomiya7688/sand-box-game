namespace SandBox.Core;

/// <summary>マウスが取り込み（Captured）か、表示（Visible）か。Godot の MouseMode に対応する。</summary>
public enum MouseCaptureMode
{
    Captured,
    Visible,
}

/// <summary>
/// プレイヤーのマウス状態とポーズの決まり。Godot 非依存。
/// Esc はポーズのメニューを開閉する（Minecraft と同じ）。ポーズ中は時間（ティック・空腹・モブ・液体）と移動を止め、マウスを出す。
/// 「再開」で取り込みに戻り、時間も進む。アートエディタが開いている間も、時間を止めてマウスを出す。
/// エディタを閉じたとき、ポーズ中ならポーズのまま残す（再開するまで止める）。
/// </summary>
public sealed class MouseCaptureState
{
    /// <summary>アートエディタが開いているなら true。</summary>
    public bool Editing { get; private set; }

    /// <summary>ポーズのメニューが開いているなら true（Esc で開閉する）。</summary>
    public bool Paused { get; private set; }

    /// <summary>今のマウス状態。ポーズ中・エディタ中は表示、それ以外は取り込み。</summary>
    public MouseCaptureMode Mode => Paused || Editing ? MouseCaptureMode.Visible : MouseCaptureMode.Captured;

    /// <summary>時間（ティック・空腹・モブ・液体）と移動を止めるなら true。ポーズ中またはエディタ中。</summary>
    public bool TimeStopped => Paused || Editing;

    /// <summary>Esc を押したときの処理。ポーズを開閉する。エディタが開いている間は何もしない。</summary>
    public void Escape()
    {
        if (Editing) return;
        Paused = !Paused;
    }

    /// <summary>ポーズを解除する（メニューの「再開」）。取り込みに戻り、時間が進む。</summary>
    public void Resume() => Paused = false;

    /// <summary>エディタの開閉を切り替える。開くと時間を止めて表示にする。閉じると、ポーズ中でなければ取り込みに戻す。</summary>
    public void SetEditing(bool editing)
    {
        if (editing == Editing) return;
        Editing = editing;
    }
}
