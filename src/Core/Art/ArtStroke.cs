namespace SandBox.Core.Art;

// 描画ツールの種類。消しゴムは透明の書き込み。
public enum ArtTool
{
    Paint,
    Erase,
}

// 1 回のストローク（押している間の描画）。移植元 stroke.py の StrokeSession に相当する。
public sealed class ArtStroke
{
    private readonly ArtCanvas _canvas;
    private readonly ArtColor _color;
    private readonly Action _onEnd;

    // 直前に通ったセル（範囲外でも覚える）。まだ無ければ null。
    private (int X, int Y)? _last;

    // ストローク開始時（最初の Move）の状態。履歴に積むときの編集前の写し。
    private ArtSnapshot? _before;

    // ストロークで 1 画素でも変えたか。
    private bool _changed;

    internal ArtStroke(ArtCanvas canvas, ArtTool tool, ArtColor color, Action onEnd)
    {
        _canvas = canvas;
        _color = tool == ArtTool.Erase ? ArtColor.Transparent : color;
        _onEnd = onEnd;
        IsActive = true;
    }

    // ストローク中か。
    public bool IsActive { get; private set; }

    // 指定セルまで描く。1 回目はそのセルだけ、2 回目以降は前のセルからの線（前のセルは除く）。
    // 範囲外のセルは飛ばす。戻り値は変えた画素数。
    public int Move(int x, int y)
    {
        if (!IsActive)
        {
            throw new InvalidOperationException("ストロークは終了しています。");
        }

        // 最初の変更の前の状態を 1 回だけ写す（ストローク中は他の編集が入らないので開始時と同じ）。
        _before ??= _canvas.Capture();

        IReadOnlyList<(int X, int Y)> cells;
        if (_last is null)
        {
            cells = new[] { (x, y) };
        }
        else
        {
            (int lastX, int lastY) = _last.Value;
            // 範囲外まで伸びる線は、キャンバスの範囲に切ってから描く（Issue #212）。
            // 範囲内の線は切られないので、これまでと同じセルになる。
            if (LineRasterizer.TryClipToRect(lastX, lastY, x, y, _canvas.Size, out var start, out var end))
            {
                var line = LineRasterizer.Cells(start.X, start.Y, end.X, end.Y);
                // 前のセルは描いてあるので除く。前のセルが範囲外なら、切った始点は新しいセルなので除かない
                cells = start.X == lastX && start.Y == lastY ? line.Skip(1).ToArray() : line.ToArray();
            }
            else
            {
                cells = Array.Empty<(int X, int Y)>();
            }
        }

        _last = (x, y);
        int changed = 0;
        foreach ((int cx, int cy) in cells)
        {
            if (_canvas.PaintCore(cx, cy, _color))
            {
                changed++;
            }
        }

        if (changed > 0)
        {
            _changed = true;
        }
        return changed;
    }

    // ストロークを終える。直前まで有効なら true。変更が 1 つでもあれば履歴に 1 件積む。
    public bool End()
    {
        if (!IsActive)
        {
            return false;
        }

        IsActive = false;
        _onEnd();
        if (_changed && _before is not null)
        {
            _canvas.RecordHistory(_before);
        }
        return true;
    }
}
