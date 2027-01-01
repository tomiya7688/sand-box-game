namespace SandBox.Core.Art;

// 2 点間の線のセル列を求める。移植元 stroke.py の line_cells をそのまま移植したもの。
public static class LineRasterizer
{
    // 線分を 0..size-1 の正方形に切り取る（Liang-Barsky）。線が正方形と交わらなければ false。
    // 計算は long と double で行い、int の範囲を超える座標でも溢れない（Issue #212）。
    // 全体が範囲内なら端点はそのまま返す。切れたときは、端点を正方形の内側に丸めて返す。
    public static bool TryClipToRect(long x0, long y0, long x1, long y1, int size, out (int X, int Y) start, out (int X, int Y) end)
    {
        start = (0, 0);
        end = (0, 0);
        double maxC = size - 1;
        double dx = x1 - x0;
        double dy = y1 - y0;
        double t0 = 0.0;
        double t1 = 1.0;
        if (!ClipEdge(-dx, x0, ref t0, ref t1)) return false;
        if (!ClipEdge(dx, maxC - x0, ref t0, ref t1)) return false;
        if (!ClipEdge(-dy, y0, ref t0, ref t1)) return false;
        if (!ClipEdge(dy, maxC - y0, ref t0, ref t1)) return false;

        start = (Inside(x0 + t0 * dx, maxC), Inside(y0 + t0 * dy, maxC));
        end = (Inside(x0 + t1 * dx, maxC), Inside(y0 + t1 * dy, maxC));
        return true;
    }

    // Liang-Barsky の 1 辺分。p < 0 は入る側、p > 0 は出る側。q は境界までの余裕。
    private static bool ClipEdge(double p, double q, ref double t0, ref double t1)
    {
        if (p == 0) return q >= 0;
        double r = q / p;
        if (p < 0)
        {
            if (r > t1) return false;
            if (r > t0) t0 = r;
        }
        else
        {
            if (r < t0) return false;
            if (r < t1) t1 = r;
        }
        return true;
    }

    private static int Inside(double value, double maxC) => (int)Math.Clamp(Math.Round(value), 0.0, maxC);

    // 始点から終点までのセルを順に返す（始点を含む）。キャンバスの範囲では切らない。
    public static IReadOnlyList<(int X, int Y)> Cells(int x0, int y0, int x1, int y1)
    {
        int dx = Math.Abs(x1 - x0);
        int dy = Math.Abs(y1 - y0);
        int stepX = x1 > x0 ? 1 : -1;
        int stepY = y1 > y0 ? 1 : -1;
        int error = dx - dy;
        int x = x0;
        int y = y0;
        var cells = new List<(int X, int Y)> { (x, y) };
        while (x != x1 || y != y1)
        {
            int doubled = 2 * error;
            if (doubled > -dy)
            {
                error -= dy;
                x += stepX;
            }
            if (doubled < dx)
            {
                error += dx;
                y += stepY;
            }
            cells.Add((x, y));
        }
        return cells;
    }
}
