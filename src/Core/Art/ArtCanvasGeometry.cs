namespace SandBox.Core.Art;

// 画面の座標からキャンバスのセルへの変換。ウィンドウの拡縮は呼び出し側が origin と cellSize に反映する。
public static class ArtCanvasGeometry
{
    // floor((p - origin) / cellSize) が 0..gridSize-1 に収まれば true。範囲外・NaN は false。
    // cellSize が 0 以下、または gridSize が 1 未満なら ArgumentOutOfRangeException。
    public static bool TryCellAt(
        float pointX, float pointY, float originX, float originY, float cellSize, int gridSize, out int x, out int y)
    {
        if (!(cellSize > 0f))
        {
            throw new ArgumentOutOfRangeException(nameof(cellSize), "cellSize は正の値にしてください。");
        }

        if (gridSize < 1)
        {
            throw new ArgumentOutOfRangeException(nameof(gridSize), "gridSize は 1 以上にしてください。");
        }

        x = 0;
        y = 0;
        double fx = Math.Floor((pointX - originX) / (double)cellSize);
        double fy = Math.Floor((pointY - originY) / (double)cellSize);
        if (!(fx >= 0 && fx < gridSize && fy >= 0 && fy < gridSize))
        {
            return false;
        }

        x = (int)fx;
        y = (int)fy;
        return true;
    }
}
