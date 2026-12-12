namespace SandBox.Core.Art;

// 16x16 固定のピクセルアート用キャンバス。
// レイヤーは下から上の順に並び、編集は選択中のレイヤーだけに当たる。
public sealed class ArtCanvas
{
    // キャンバスの一辺（固定）。
    public const int Size = 16;

    // 新規キャンバスの初期レイヤー名。
    public const string DefaultLayerName = "layer1";

    // レイヤーの列（下から上）。
    private readonly List<ArtLayer> _layers = new();

    // 選択中のレイヤーの添字。
    private int _activeIndex;

    // 開いているストロークがあるか。
    private bool _strokeOpen;

    public ArtCanvas()
    {
        _layers.Add(new ArtLayer(DefaultLayerName));
        _activeIndex = 0;
    }

    // レイヤーの枚数。
    public int LayerCount => _layers.Count;

    // 選択中のレイヤーの名前。
    public string ActiveLayerName => _layers[_activeIndex].Name;

    // レイヤー名の列（下から上の順）。
    public IReadOnlyList<string> LayerNames => _layers.Select(layer => layer.Name).ToArray();

    // 選択中のレイヤーの、指定座標の色を返す。範囲外は ArgumentOutOfRangeException。
    public ArtColor Sample(int x, int y)
    {
        CheckInRange(x, y);
        return _layers[_activeIndex].Pixels[y * Size + x];
    }

    // 選択中のレイヤーに色を描く。範囲外、または変化がなければ false。
    public bool Paint(int x, int y, ArtColor color)
    {
        return PaintCore(x, y, color);
    }

    // 選択中のレイヤーを透明にする。範囲外、または変化がなければ false。
    public bool Erase(int x, int y)
    {
        return PaintCore(x, y, ArtColor.Transparent);
    }

    // 選択中のレイヤーを塗りつぶす。変えた画素数を返す。範囲外は 0。
    public int Fill(int x, int y, ArtColor color)
    {
        return FillCore(x, y, color);
    }

    // ストロークを始める。Erase では色は使わない。ストローク中の 2 本目は InvalidOperationException。
    public ArtStroke BeginStroke(ArtTool tool, ArtColor color)
    {
        if (_strokeOpen)
        {
            throw new InvalidOperationException("ストローク中に別のストロークは始められません。");
        }

        _strokeOpen = true;
        return new ArtStroke(this, tool, color, () => _strokeOpen = false);
    }

    // 履歴を取らない塗りつぶし。選択中レイヤーの画素だけを見る（合成結果ではない）。
    // 起点の画素が塗る色と同じなら 0。アルファ 0 の色は透明にそろえる。
    internal int FillCore(int x, int y, ArtColor color)
    {
        if (!IsInRange(x, y))
        {
            return 0;
        }

        ArtColor normalized = color.IsTransparent ? ArtColor.Transparent : color;
        ArtLayer layer = _layers[_activeIndex];
        if (layer.Pixels[y * Size + x] == normalized)
        {
            return 0;
        }

        IReadOnlyList<(int X, int Y)> region = FloodFill.Region(layer, x, y);
        foreach ((int px, int py) in region)
        {
            layer.Pixels[py * Size + px] = normalized;
        }

        return region.Count;
    }

    // 履歴を取らない書き込み。範囲外は false で何も変えない。
    // アルファ 0 の色は透明（RGB も 0）にそろえてから書く。
    internal bool PaintCore(int x, int y, ArtColor color)
    {
        if (!IsInRange(x, y))
        {
            return false;
        }

        ArtColor normalized = color.IsTransparent ? ArtColor.Transparent : color;
        ArtColor[] pixels = _layers[_activeIndex].Pixels;
        int index = y * Size + x;
        if (pixels[index] == normalized)
        {
            return false;
        }

        pixels[index] = normalized;
        return true;
    }

    // 座標が 0〜15 の範囲にあるか。負の値も範囲外。
    private static bool IsInRange(int x, int y)
    {
        return (uint)x < Size && (uint)y < Size;
    }

    private static void CheckInRange(int x, int y)
    {
        if (!IsInRange(x, y))
        {
            throw new ArgumentOutOfRangeException(
                nameof(x),
                $"座標 ({x}, {y}) はキャンバスの範囲 0〜{Size - 1} の外です。");
        }
    }
}
