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

        IReadOnlyList<(int X, int Y)> cells;
        if (_last is null)
        {
            cells = new[] { (x, y) };
        }
        else
        {
            (int lastX, int lastY) = _last.Value;
            cells = LineRasterizer.Cells(lastX, lastY, x, y).Skip(1).ToArray();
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
        return changed;
    }

    // ストロークを終える。直前まで有効なら true。
    public bool End()
    {
        if (!IsActive)
        {
            return false;
        }

        IsActive = false;
        _onEnd();
        return true;
    }
}
