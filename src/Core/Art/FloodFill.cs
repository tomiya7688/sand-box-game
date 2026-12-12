namespace SandBox.Core.Art;

// 塗りつぶしの領域探索。移植元は flood_region.rs。
internal static class FloodFill
{
    // 起点と RGBA が完全一致し、4 近傍（上下左右）でつながる画素の列を返す。
    // 幅優先で、起点を含む。範囲外の起点は空。
    internal static IReadOnlyList<(int X, int Y)> Region(ArtLayer layer, int x, int y)
    {
        const int size = ArtCanvas.Size;
        var points = new List<(int X, int Y)>();
        if ((uint)x >= size || (uint)y >= size)
        {
            return points;
        }

        ArtColor[] pixels = layer.Pixels;
        ArtColor original = pixels[y * size + x];
        var visited = new bool[size * size];
        points.Add((x, y));
        visited[y * size + x] = true;

        // 上下左右の差分。
        ReadOnlySpan<(int Dx, int Dy)> neighbors = [(-1, 0), (1, 0), (0, -1), (0, 1)];
        for (int cursor = 0; cursor < points.Count; cursor++)
        {
            (int px, int py) = points[cursor];
            foreach ((int dx, int dy) in neighbors)
            {
                int nx = px + dx;
                int ny = py + dy;
                if ((uint)nx >= size || (uint)ny >= size)
                {
                    continue;
                }

                int index = ny * size + nx;
                if (visited[index])
                {
                    continue;
                }

                visited[index] = true;
                if (pixels[index] == original)
                {
                    points.Add((nx, ny));
                }
            }
        }

        return points;
    }
}
