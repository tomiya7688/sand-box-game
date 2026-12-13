namespace SandBox.Core.Art;

// 画面の座標からキャンバスのセルへの変換。ウィンドウの拡縮は呼び出し側が origin と cellSize に反映する。
public static class ArtCanvasGeometry
{
    // floor((p - origin) / cellSize) が 0..15 に収まれば true。範囲外・NaN は false。
    // cellSize が 0 以下なら ArgumentOutOfRangeException。
    public static bool TryCellAt(
        float pointX, float pointY, float originX, float originY, float cellSize, out int x, out int y)
    {
        if (!(cellSize > 0f))
        {
            throw new ArgumentOutOfRangeException(nameof(cellSize), "cellSize は正の値にしてください。");
        }

        x = 0;
        y = 0;
        double fx = Math.Floor((pointX - originX) / (double)cellSize);
        double fy = Math.Floor((pointY - originY) / (double)cellSize);
        if (!(fx >= 0 && fx < ArtCanvas.Size && fy >= 0 && fy < ArtCanvas.Size))
        {
            return false;
        }

        x = (int)fx;
        y = (int)fy;
        return true;
    }
}
