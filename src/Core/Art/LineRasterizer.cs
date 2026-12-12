namespace SandBox.Core.Art;

// 2 点間の線のセル列を求める。移植元 stroke.py の line_cells をそのまま移植したもの。
public static class LineRasterizer
{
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
