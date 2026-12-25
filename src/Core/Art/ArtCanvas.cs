namespace SandBox.Core.Art;

// レイヤーの並べ替えの向き。Up は 1 つ上（添字が大きいほう）へ。
public enum LayerMove
{
    Up,
    Down,
}

// 正方形（辺 16 / 32 / 64）のピクセルアート用キャンバス。辺は作成時に決まり、変えられない。
// レイヤーは下から上の順に並び、編集は選択中のレイヤーだけに当たる。
public sealed class ArtCanvas
{
    // 選べる辺の最小・最大・既定。
    public const int MinSize = 16;
    public const int MaxSize = 64;
    public const int DefaultSize = 32;

    private static readonly int[] AllowedSizeValues = [16, 32, 64];

    // 選べる辺（16・32・64 だけ）。
    public static IReadOnlyList<int> AllowedSizes => AllowedSizeValues;

    // 辺として許されるか（16・32・64 だけ true）。
    public static bool IsAllowedSize(int size)
    {
        return Array.IndexOf(AllowedSizeValues, size) >= 0;
    }

    // レイヤー数の上限（仕様書 §7 の暫定値）。
    public const int MaxLayers = 64;

    // 新規キャンバスの初期レイヤー名。
    public const string DefaultLayerName = "layer1";

    // レイヤーの列（下から上）。
    private readonly List<ArtLayer> _layers = new();

    // 選択中のレイヤーの添字。
    private int _activeIndex;

    // 開いているストロークがあるか。
    private bool _strokeOpen;

    // 編集履歴（取り消し・やり直し）。
    private readonly ArtHistory _history = new();

    // 許されない辺は ArgumentOutOfRangeException（paramName: "size"）。
    public ArtCanvas(int size = DefaultSize)
    {
        if (!IsAllowedSize(size))
        {
            throw new ArgumentOutOfRangeException(nameof(size), size, "辺は 16・32・64 のいずれかにしてください。");
        }

        Size = size;
        _layers.Add(new ArtLayer(DefaultLayerName, Size));
        _activeIndex = 0;
    }

    // キャンバスの一辺（作成後は変わらない）。
    public int Size { get; }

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

    // 表示中のレイヤーを下から上へ Over で重ねた結果。長さ Size * Size * 4（行優先、画素ごとに R,G,B,A）。
    public byte[] CompositeRgba()
    {
        var rgba = new byte[Size * Size * 4];
        for (int i = 0; i < Size * Size; i++)
        {
            ArtColor color = CompositeAt(i);
            rgba[i * 4] = color.R;
            rgba[i * 4 + 1] = color.G;
            rgba[i * 4 + 2] = color.B;
            rgba[i * 4 + 3] = color.A;
        }
        return rgba;
    }

    // 合成結果の 1 画素。範囲外は ArgumentOutOfRangeException。
    public ArtColor CompositePixel(int x, int y)
    {
        CheckInRange(x, y);
        return CompositeAt(y * Size + x);
    }

    // 画素の添字ごとの合成。非表示のレイヤーは飛ばす。
    private ArtColor CompositeAt(int index)
    {
        ArtColor result = ArtColor.Transparent;
        foreach (ArtLayer layer in _layers)
        {
            if (layer.Visible)
            {
                result = ArtColor.Over(layer.Pixels[index], result);
            }
        }
        return result;
    }

    // 取り消せる件数。
    public int UndoCount => _history.UndoCount;

    // 取り消せるか。
    public bool CanUndo => _history.UndoCount > 0;

    // やり直せるか。
    public bool CanRedo => _history.RedoCount > 0;

    // 選択中のレイヤーに色を描く。範囲外、または変化がなければ false（履歴に積まない）。
    // ストローク中は InvalidOperationException（R-11、引数の検査より前）。
    public bool Paint(int x, int y, ArtColor color)
    {
        ThrowIfStrokeOpen();
        ArtSnapshot before = Capture();
        if (!PaintCore(x, y, color))
        {
            return false;
        }

        _history.Record(before);
        return true;
    }

    // 選択中のレイヤーを透明にする。範囲外、または変化がなければ false（履歴に積まない）。
    // ストローク中は InvalidOperationException。
    public bool Erase(int x, int y)
    {
        ThrowIfStrokeOpen();
        return Paint(x, y, ArtColor.Transparent);
    }

    // 選択中のレイヤーを塗りつぶす。変えた画素数を返す。範囲外は 0（履歴に積まない）。
    // ストローク中は InvalidOperationException。
    public int Fill(int x, int y, ArtColor color)
    {
        ThrowIfStrokeOpen();
        ArtSnapshot before = Capture();
        int changed = FillCore(x, y, color);
        if (changed > 0)
        {
            _history.Record(before);
        }
        return changed;
    }

    // 選択中のレイヤーを左右に反転する（各行の画素の並びだけを変える）。
    // 空のキャンバス（変化がない）は false（履歴に積まない）。サイズと他のレイヤーは変えない。
    // ストローク中は InvalidOperationException。
    public bool FlipHorizontal()
    {
        ThrowIfStrokeOpen();
        ArtColor[] pixels = _layers[_activeIndex].Pixels;
        var flipped = new ArtColor[pixels.Length];
        for (int y = 0; y < Size; y++)
        {
            for (int x = 0; x < Size; x++)
            {
                flipped[y * Size + x] = pixels[y * Size + (Size - 1 - x)];
            }
        }

        if (pixels.AsSpan().SequenceEqual(flipped))
        {
            return false;
        }

        ArtSnapshot before = Capture();
        Array.Copy(flipped, pixels, flipped.Length);
        _history.Record(before);
        return true;
    }

    // RGBA 8bit（行優先、長さ width*height*4）の画像を、選択中のレイヤーの内容と置き換えて取り込む。
    // 辺より大きい画像は、縦横の大きいほうを辺に合わせて最近傍で縮小し、中央に置く（拡大はしない）。
    // 置かれなかった画素は透明になる。変化がなければ false（履歴に積まない）。1 回の取り消しで戻る。
    // ストローク中は InvalidOperationException。
    // rgba が null、幅か高さが 1 未満、長さ不一致は ArgumentException 系（呼び出し側の不具合、キャンバスは変えない）。
    public bool ImportRgba(byte[] rgba, int width, int height)
    {
        ThrowIfStrokeOpen();
        ValidateImport(rgba, width, height);

        ArtColor[] next = BuildImportedPixels(rgba, width, height);
        ArtColor[] pixels = _layers[_activeIndex].Pixels;
        if (pixels.AsSpan().SequenceEqual(next))
        {
            return false;
        }

        ArtSnapshot before = Capture();
        Array.Copy(next, pixels, next.Length);
        _history.Record(before);
        return true;
    }

    // ImportRgba の引数検査。副作用なし（ストロークも履歴も見ない）。ArtEditorSession が閉じる前に使う。
    internal static void ValidateImport(byte[] rgba, int width, int height)
    {
        ArgumentNullException.ThrowIfNull(rgba);
        if (width < 1)
        {
            throw new ArgumentOutOfRangeException(nameof(width), width, "幅は 1 以上にしてください。");
        }
        if (height < 1)
        {
            throw new ArgumentOutOfRangeException(nameof(height), height, "高さは 1 以上にしてください。");
        }
        long expectedLength = (long)width * height * 4;
        if (rgba.LongLength != expectedLength)
        {
            throw new ArgumentException(
                $"長さ {rgba.Length} は幅 {width} × 高さ {height} × 4 と一致しません。",
                nameof(rgba));
        }
    }

    // 取り込み用の画素列（辺 Size の正方形、行優先）を作る。縮小は最近傍、配置は中央。
    private ArtColor[] BuildImportedPixels(byte[] rgba, int width, int height)
    {
        int longest = Math.Max(width, height);
        bool shrink = longest > Size;
        int drawWidth = Math.Max(1, shrink ? (int)((long)width * Size / longest) : width);
        int drawHeight = Math.Max(1, shrink ? (int)((long)height * Size / longest) : height);
        int originX = (Size - drawWidth) / 2;
        int originY = (Size - drawHeight) / 2;

        var next = new ArtColor[Size * Size];
        Array.Fill(next, ArtColor.Transparent);
        for (int dy = 0; dy < drawHeight; dy++)
        {
            // 各セルの中心を元画像へ写す（最近傍）。
            int sy = (int)((2L * dy + 1) * height / (2L * drawHeight));
            for (int dx = 0; dx < drawWidth; dx++)
            {
                int sx = (int)((2L * dx + 1) * width / (2L * drawWidth));
                int source = (sy * width + sx) * 4;
                var color = new ArtColor(rgba[source], rgba[source + 1], rgba[source + 2], rgba[source + 3]);
                next[(originY + dy) * Size + (originX + dx)] = color.IsTransparent ? ArtColor.Transparent : color;
            }
        }
        return next;
    }

    // レイヤーを最上段に追加して選択する（表示）。名前は前後の空白を除く。
    // 空・重複は ArgumentException、上限超過は InvalidOperationException（変更なし）。
    // ストローク中も InvalidOperationException。
    public void AddLayer(string name)
    {
        ThrowIfStrokeOpen();
        string trimmed = TrimNewName(name);
        if (HasOtherLayerNamed(trimmed, -1))
        {
            throw new ArgumentException($"レイヤー名「{trimmed}」は既にあります。", nameof(name));
        }
        if (_layers.Count >= MaxLayers)
        {
            throw new InvalidOperationException($"レイヤーは最大 {MaxLayers} 枚までです。");
        }

        ArtSnapshot before = Capture();
        _layers.Add(new ArtLayer(trimmed, Size));
        _activeIndex = _layers.Count - 1;
        _history.Record(before);
    }

    // 指定の名前のレイヤーを選択する。履歴には積まない。存在しなければ KeyNotFoundException。
    // ストローク中は InvalidOperationException。
    public void SelectLayer(string name)
    {
        ThrowIfStrokeOpen();
        _activeIndex = FindRequiredIndex(name);
    }

    // レイヤーを削除する。name が null なら選択中。最後の 1 枚は InvalidOperationException。
    // 選択中を消したら先頭を選ぶ。消したレイヤーが選択より下なら選択は同じレイヤーのまま。
    // ストローク中は InvalidOperationException。
    public void RemoveLayer(string? name = null)
    {
        ThrowIfStrokeOpen();
        int index = ResolveIndex(name);
        if (_layers.Count == 1)
        {
            throw new InvalidOperationException("最後の 1 枚のレイヤーは削除できません。");
        }

        ArtSnapshot before = Capture();
        _layers.RemoveAt(index);
        if (index == _activeIndex)
        {
            _activeIndex = 0;
        }
        else if (index < _activeIndex)
        {
            _activeIndex--;
        }
        _history.Record(before);
    }

    // レイヤーの表示を切り替える。同じ値なら false（履歴に積まない）。
    // ストローク中は InvalidOperationException（同じ値でも）。
    public bool SetLayerVisible(bool visible, string? name = null)
    {
        ThrowIfStrokeOpen();
        ArtLayer layer = _layers[ResolveIndex(name)];
        if (layer.Visible == visible)
        {
            return false;
        }

        ArtSnapshot before = Capture();
        layer.Visible = visible;
        _history.Record(before);
        return true;
    }

    // レイヤーが表示されているか。
    public bool IsLayerVisible(string? name = null)
    {
        return _layers[ResolveIndex(name)].Visible;
    }

    // レイヤーの名前を変える。name が null なら選択中。同名なら false（履歴に積まない）。
    // 空・他のレイヤーとの重複は ArgumentException。
    // ストローク中は InvalidOperationException。
    public bool RenameLayer(string newName, string? name = null)
    {
        ThrowIfStrokeOpen();
        string trimmed = TrimNewName(newName);
        int index = ResolveIndex(name);
        ArtLayer layer = _layers[index];
        if (layer.Name == trimmed)
        {
            return false;
        }
        if (HasOtherLayerNamed(trimmed, index))
        {
            throw new ArgumentException($"レイヤー名「{trimmed}」は既にあります。", nameof(newName));
        }

        ArtSnapshot before = Capture();
        _layers[index] = CopyLayer(layer, trimmed);
        _history.Record(before);
        return true;
    }

    // レイヤーを 1 つ上下へ入れ替える。端なら false（履歴に積まない）。
    // 選択中のレイヤーは、入れ替えた後も同じレイヤーのまま選ばれる。
    // ストローク中は InvalidOperationException。
    public bool MoveLayer(LayerMove direction, string? name = null)
    {
        ThrowIfStrokeOpen();
        int index = ResolveIndex(name);
        int target = direction switch
        {
            LayerMove.Up => index + 1,
            LayerMove.Down => index - 1,
            _ => throw new ArgumentOutOfRangeException(nameof(direction)),
        };
        if (target < 0 || target >= _layers.Count)
        {
            return false;
        }

        ArtSnapshot before = Capture();
        (_layers[index], _layers[target]) = (_layers[target], _layers[index]);
        if (_activeIndex == index)
        {
            _activeIndex = target;
        }
        else if (_activeIndex == target)
        {
            _activeIndex = index;
        }
        _history.Record(before);
        return true;
    }

    // 指定のレイヤーの、指定座標の色を返す。レイヤー名は存在するものだけ（KeyNotFoundException）。
    // 座標が範囲外なら ArgumentOutOfRangeException。
    public ArtColor SampleLayer(string name, int x, int y)
    {
        int index = FindRequiredIndex(name);
        CheckInRange(x, y);
        return _layers[index].Pixels[y * Size + x];
    }

    // 1 つ取り消す。空なら false。ストローク中は InvalidOperationException。
    public bool Undo()
    {
        ThrowIfStrokeOpen();
        if (!CanUndo)
        {
            return false;
        }

        ArtSnapshot? target = _history.PopUndo(Capture());
        Restore(target!);
        return true;
    }

    // 1 つやり直す。空なら false。ストローク中は InvalidOperationException。
    public bool Redo()
    {
        ThrowIfStrokeOpen();
        if (!CanRedo)
        {
            return false;
        }

        ArtSnapshot? target = _history.PopRedo(Capture());
        Restore(target!);
        return true;
    }

    // 全レイヤー・並び・表示・選択レイヤーを写す。
    internal ArtSnapshot Capture()
    {
        return new ArtSnapshot(_layers, _activeIndex);
    }

    // スナップショットの状態に戻す。辺が違えば ArgumentException（状態は変えない）。
    internal void Restore(ArtSnapshot snapshot)
    {
        if (snapshot.Size != Size)
        {
            throw new ArgumentException($"辺 {snapshot.Size} のスナップショットは辺 {Size} のキャンバスに戻せません。", nameof(snapshot));
        }

        _layers.Clear();
        _layers.AddRange(snapshot.CreateLayers());
        _activeIndex = snapshot.ActiveIndex;
    }

    // ストロークが 1 回で変えた分を、編集前のスナップショットとして 1 件積む。
    internal void RecordHistory(ArtSnapshot before)
    {
        _history.Record(before);
    }

    // ストローク中は編集・履歴・レイヤー操作を拒否する（R-11、Issue #11、Decision f）。
    // 読み取りは対象外。ArtStroke.Move は内部で PaintCore を直接呼ぶので、ここを通らない。
    private void ThrowIfStrokeOpen()
    {
        if (_strokeOpen)
        {
            throw new InvalidOperationException("ストローク中はできません。");
        }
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

    // 新しいレイヤー名を検査し、前後の空白を除いた名前を返す。空は ArgumentException。
    private static string TrimNewName(string name)
    {
        if (string.IsNullOrWhiteSpace(name))
        {
            throw new ArgumentException("レイヤー名は空にできません。", nameof(name));
        }
        return name.Trim();
    }

    // 名前から添字を引く。存在しなければ KeyNotFoundException。
    private int FindRequiredIndex(string name)
    {
        int index = _layers.FindIndex(layer => layer.Name == name);
        if (index < 0)
        {
            throw new KeyNotFoundException($"レイヤー「{name}」はありません。");
        }
        return index;
    }

    // null なら選択中の添字、そうでなければ名前から引く。
    private int ResolveIndex(string? name)
    {
        return name is null ? _activeIndex : FindRequiredIndex(name);
    }

    // exceptIndex 以外のレイヤーに同名があるか。追加なら -1 を渡す。
    private bool HasOtherLayerNamed(string name, int exceptIndex)
    {
        for (int i = 0; i < _layers.Count; i++)
        {
            if (i != exceptIndex && _layers[i].Name == name)
            {
                return true;
            }
        }
        return false;
    }

    // 名前だけ変えたレイヤーの写しを作る（表示と画素は引き継ぐ）。
    private static ArtLayer CopyLayer(ArtLayer source, string name)
    {
        var copy = new ArtLayer(name, source.Size) { Visible = source.Visible };
        Array.Copy(source.Pixels, copy.Pixels, source.Pixels.Length);
        return copy;
    }

    // 座標が 0〜Size-1 の範囲にあるか。負の値も範囲外。
    private bool IsInRange(int x, int y)
    {
        return (uint)x < Size && (uint)y < Size;
    }

    private void CheckInRange(int x, int y)
    {
        if (!IsInRange(x, y))
        {
            throw new ArgumentOutOfRangeException(
                nameof(x),
                $"座標 ({x}, {y}) はキャンバスの範囲 0〜{Size - 1} の外です。");
        }
    }
}
