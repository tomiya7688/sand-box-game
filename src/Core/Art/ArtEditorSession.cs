namespace SandBox.Core.Art;

// エディタで選べるツール。
public enum ArtEditorTool
{
    Brush,
    Eraser,
    Fill,
    Eyedropper,
}

// 未保存の絵を捨てうる操作。
public enum ArtDiscardAction
{
    Close,
    Load,
    New,
}

// エディタの編集規則（キャンバス + ツール・色 + 開いているストローク）。
// 全ての公開操作は先頭で開いているストロークを閉じる（R-10、Issue #10）。
public sealed class ArtEditorSession
{
    private ArtStroke? _stroke;

    // 最後に保存（または読み込み）した時点の、保存形式の内容。今の絵と違えば未保存の編集がある（Issue #189）。
    private string _savedBaseline;

    // 警告済みの操作と、警告した時点の内容。描き足したら警告し直すために内容も持つ。
    private (ArtDiscardAction Action, string Content)? _discardWarning;

    public ArtEditorSession(ArtCanvas? canvas = null)
    {
        Canvas = canvas ?? new ArtCanvas();
        Color = new ArtColor(0, 0, 0, 255);
        _savedBaseline = ArtProjectJson.Save(Canvas);
    }

    // 保存していない編集があるか。取り消して保存時の内容に戻れば false になる。
    // 開いているストロークは先に閉じてから呼ぶ（Close）。
    public bool HasUnsavedChanges => ArtProjectJson.Save(Canvas) != _savedBaseline;

    // 保存に成功した、または読み込みんだ直後に呼ぶ。今の絵を保存済みの基準にする。
    public void MarkSaved()
    {
        ReleasePointer();
        _savedBaseline = ArtProjectJson.Save(Canvas);
        _discardWarning = null;
    }

    // 未保存の絵を捨てる操作の前に呼ぶ。true なら進めてよい。
    // false なら呼び出し側が警告を出す。同じ絵のまま同じ操作をもう一度行うと true。
    public bool ConfirmDiscard(ArtDiscardAction action)
    {
        ReleasePointer();
        string content = ArtProjectJson.Save(Canvas);
        if (content == _savedBaseline || _discardWarning == (action, content))
        {
            _discardWarning = null;
            return true;
        }
        _discardWarning = (action, content);
        return false;
    }

    // この操作の警告が出たままか（画面の警告表示を消す判断に使う）。
    public bool IsDiscardWarned(ArtDiscardAction action) => _discardWarning?.Action == action;

    public void ResetDiscardWarning() => _discardWarning = null;

    public ArtCanvas Canvas { get; private set; }

    public ArtEditorTool Tool { get; private set; }

    public ArtColor Color { get; private set; }

    // ストローク中か。
    public bool IsDrawing => _stroke is { IsActive: true };

    public void SetTool(ArtEditorTool tool)
    {
        ReleasePointer();
        Tool = tool;
    }

    public void SetColor(ArtColor color)
    {
        ReleasePointer();
        Color = color;
    }

    // ポインタを押した。前のストロークが開いたままなら先に閉じる。
    // secondary（右ボタン）は、ブラシでも消しゴム・透明の塗りつぶしとして働く。
    public void PointerDown(int x, int y, bool secondary = false)
    {
        ReleasePointer();
        switch (Tool)
        {
            case ArtEditorTool.Brush:
            case ArtEditorTool.Eraser:
                bool erase = secondary || Tool == ArtEditorTool.Eraser;
                _stroke = Canvas.BeginStroke(erase ? ArtTool.Erase : ArtTool.Paint, Color);
                _stroke.Move(x, y);
                break;
            case ArtEditorTool.Fill:
                Canvas.Fill(x, y, secondary ? ArtColor.Transparent : Color);
                break;
            case ArtEditorTool.Eyedropper:
                if (x >= 0 && x < Canvas.Size && y >= 0 && y < Canvas.Size)
                {
                    // 透明は色として拾わない（#181）。拾うと以後のブラシが黙って消しゴムになるため、色は変えない。
                    ArtColor picked = Canvas.Sample(x, y);
                    if (!picked.IsTransparent) Color = picked;
                }
                break;
        }
    }

    // ポインタが動いた。描画中でなければ何もしない。範囲外のセルは ArtStroke.Move が飛ばす。
    public void PointerMove(int x, int y)
    {
        if (IsDrawing)
        {
            _stroke!.Move(x, y);
        }
    }

    // ポインタを離した（冪等）。開いているストロークを閉じて履歴に 1 件積む。
    public void ReleasePointer()
    {
        _stroke?.End();
        _stroke = null;
    }

    public void SelectLayer(string name)
    {
        ReleasePointer();
        Canvas.SelectLayer(name);
    }

    public void AddLayer(string name)
    {
        ReleasePointer();
        Canvas.AddLayer(name);
    }

    public void RemoveLayer(string? name = null)
    {
        ReleasePointer();
        Canvas.RemoveLayer(name);
    }

    public void RenameLayer(string newName, string? name = null)
    {
        ReleasePointer();
        Canvas.RenameLayer(newName, name);
    }

    public void MoveLayer(LayerMove direction, string? name = null)
    {
        ReleasePointer();
        Canvas.MoveLayer(direction, name);
    }

    public void SetLayerVisible(bool visible, string? name = null)
    {
        ReleasePointer();
        Canvas.SetLayerVisible(visible, name);
    }

    // 描画中のストロークを閉じてから取り消す（そのストロークが 1 件として戻る）。
    public bool Undo()
    {
        ReleasePointer();
        return Canvas.Undo();
    }

    public bool Redo()
    {
        ReleasePointer();
        return Canvas.Redo();
    }

    // 画像の取込。先に引数を検証し、失敗したら例外を投げ、開いているストロークには触れない（失敗時は一切変えない）。
    // 検証が通ったときだけ開いているストロークを閉じ、ArtCanvas.ImportRgba に委譲する。
    public bool ImportRgba(byte[] rgba, int width, int height)
    {
        ArtCanvas.ValidateImport(rgba, width, height);
        ReleasePointer();
        return Canvas.ImportRgba(rgba, width, height);
    }

    // 読み込み用。古いキャンバスのストロークを閉じてから差し替える。Tool と Color は保つ。
    public void ReplaceCanvas(ArtCanvas canvas)
    {
        ArgumentNullException.ThrowIfNull(canvas);
        ReleasePointer();
        Canvas = canvas;
    }

    // 辺 size（16/32/64）の空のキャンバスに差し替える。Tool と Color は保つ。
    // 許されない辺は ArgumentOutOfRangeException で、今のキャンバスは変えない（開いているストロークは先に閉じる）。
    public void NewCanvas(int size)
    {
        ReleasePointer();
        ReplaceCanvas(new ArtCanvas(size));
        // 作りたての空の絵は失うものが無いので、未保存とみなさない（Issue #189）
        MarkSaved();
    }

    // エディタを閉じる前に呼ぶ。
    public void Close()
    {
        ReleasePointer();
    }
}
