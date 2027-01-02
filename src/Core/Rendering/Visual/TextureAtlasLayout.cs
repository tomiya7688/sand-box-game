using SandBox.Core.Art;

namespace SandBox.Core;

/// <summary>
/// ブロック模様の atlas（4 × 4 の升目、1 升 64 画素、全体 256 × 256）の配置。
/// セル番号は <see cref="ProceduralTile.Patterns"/> の添字に対応する。
/// 絵は辺が 16・32・64 のどれでも、最近傍で 64 画素の升に拡大して入れる（辺ごとの UV 拡縮はしない）。
/// 出典は docs/superpowers/plans の visual phase 3 計画（Task 2）。
/// </summary>
public static class TextureAtlasLayout
{
    /// <summary>atlas の列数。</summary>
    public const int Columns = 4;

    /// <summary>atlas の行数。</summary>
    public const int Rows = 4;

    /// <summary>1 升の一辺の画素数（最大の絵の辺 64 に合わせる）。</summary>
    public const int TileSize = 64;

    /// <summary>atlas の一辺の画素数。</summary>
    public const int AtlasSize = 256;

    /// <summary>手続きの模様（<see cref="ProceduralTile.Size"/> 画素）を升に拡大する倍率（64 / 16 = 4）。</summary>
    public const int ProceduralScale = TileSize / ProceduralTile.Size;

    /// <summary>既定の模様名。</summary>
    public const string DefaultPattern = "speckle";

    /// <summary>絵の模様名の接頭辞（ブロックの texture: "art:&lt;name&gt;"）。</summary>
    public const string ArtPrefix = "art:";

    /// <summary>絵に使える升の数（全升 − 模様の数 = 11）。12 個目以降の絵は置けない。</summary>
    public static readonly int ArtCapacity = Columns * Rows - ProceduralTile.Patterns.Length;

    /// <summary>atlas の全タイルを作る seed（固定）。</summary>
    public const int AtlasSeed = 1;

    /// <summary>模様名が <see cref="ProceduralTile.Patterns"/> に含まれるか（大文字小文字を区別、null は false）。</summary>
    public static bool IsKnown(string? pattern) =>
        pattern is not null && Array.IndexOf(ProceduralTile.Patterns, pattern) >= 0;

    /// <summary>模様名のセル番号（<see cref="ProceduralTile.Patterns"/> の添字）。未知の名前は ArgumentException。</summary>
    public static int CellIndex(string pattern)
    {
        int index = pattern is null ? -1 : Array.IndexOf(ProceduralTile.Patterns, pattern);
        if (index < 0)
            throw new ArgumentException($"未知の模様パターンです: {pattern}", nameof(pattern));
        return index;
    }

    /// <summary>
    /// セル内の位置 (u, v)（0..1）を atlas 上の UV に写す。セルの端から半画素内側を使う。
    /// u か v が 0..1 の外なら ArgumentOutOfRangeException。
    /// </summary>
    public static Vec2 CellUv(string pattern, float u, float v)
    {
        int index = CellIndex(pattern);
        return UvInCell(index, u, v);
    }

    /// <summary>
    /// 絵・模様の texture 名のセル番号。模様名は <see cref="CellIndex"/> と同じ。
    /// "art:&lt;name&gt;" は <see cref="ProceduralTile.Patterns"/> の後ろに、<paramref name="artNames"/> の順で並ぶ。
    /// artNames が <see cref="ArtCapacity"/> を超える、名前が無い、texture が不正なら ArgumentException。
    /// </summary>
    public static int CellIndexFor(string texture, IReadOnlyList<string> artNames)
    {
        if (artNames.Count > ArtCapacity)
            throw new ArgumentException($"絵は全部で最大 {ArtCapacity} 個です: {artNames.Count}", nameof(artNames));

        if (!IsArt(texture))
            return CellIndex(texture);

        string name = texture.Substring(ArtPrefix.Length);
        for (int i = 0; i < artNames.Count; i++)
        {
            if (artNames[i] == name)
                return ProceduralTile.Patterns.Length + i;
        }
        throw new ArgumentException($"絵の名前が一覧にありません: {name}", nameof(texture));
    }

    /// <summary>
    /// 絵・模様のセル内位置 (u, v)（0..1）を atlas 上の UV に写す。求め方は <see cref="CellUv"/> と同じ。
    /// u か v が 0..1 の外なら ArgumentOutOfRangeException。
    /// </summary>
    public static Vec2 CellUvFor(string texture, IReadOnlyList<string> artNames, float u, float v)
    {
        int index = CellIndexFor(texture, artNames);
        return UvInCell(index, u, v);
    }

    /// <summary>
    /// texture が絵（"art:" の後ろが <see cref="ArtNames.IsValid"/> を通る）なら真。
    /// 模様名や未知の名前、null は偽。
    /// </summary>
    public static bool IsArt(string? texture) =>
        texture is not null
        && texture.StartsWith(ArtPrefix, StringComparison.Ordinal)
        && ArtNames.IsValid(texture.Substring(ArtPrefix.Length));

    // セル番号と (u, v) から atlas 上の UV を求める。範囲外の u, v は ArgumentOutOfRangeException。
    private static Vec2 UvInCell(int index, float u, float v)
    {
        if (!(u >= 0f && u <= 1f))
            throw new ArgumentOutOfRangeException(nameof(u), u, "u は 0 から 1 の範囲で指定してください。");
        if (!(v >= 0f && v <= 1f))
            throw new ArgumentOutOfRangeException(nameof(v), v, "v は 0 から 1 の範囲で指定してください。");

        int col = index % Columns;
        int row = index / Columns;
        float uOut = (col * TileSize + 0.5f + u * (TileSize - 1)) / AtlasSize;
        float vOut = (row * TileSize + 0.5f + v * (TileSize - 1)) / AtlasSize;
        return new Vec2(uOut, vOut);
    }

    /// <summary>
    /// atlas の画素列（AtlasSize × AtlasSize バイト、1 画素 1 バイト、行優先）。
    /// パターン i のタイルを Generate(Patterns[i], AtlasSeed)（16 画素）で作り、最近傍で <see cref="ProceduralScale"/> 倍して
    /// セル i に置く。使わないセルは 232（乗数 1.0）。
    /// </summary>
    public static byte[] BuildPixels()
    {
        var pixels = new byte[AtlasSize * AtlasSize];
        Array.Fill(pixels, (byte)232);

        for (int i = 0; i < ProceduralTile.Patterns.Length; i++)
        {
            int col = i % Columns;
            int row = i / Columns;
            byte[] tile = ProceduralTile.Generate(ProceduralTile.Patterns[i], AtlasSeed);
            for (int y = 0; y < TileSize; y++)
            {
                for (int x = 0; x < TileSize; x++)
                {
                    int dst = (row * TileSize + y) * AtlasSize + col * TileSize + x;
                    pixels[dst] = tile[(y / ProceduralScale) * ProceduralTile.Size + x / ProceduralScale];
                }
            }
        }
        return pixels;
    }

    /// <summary>
    /// 正方形の RGBA を最近傍で <paramref name="targetSize"/> 辺に拡大した新しい配列を返す。
    /// 出力 (x, y) は入力 (x / f, y / f)、f = targetSize / sourceSize（1 画素が f × f 画素になる）。
    /// f == 1 でも入力と同じ参照は返さない。
    /// targetSize が sourceSize の整数倍でない、rgba の長さが sourceSize × sourceSize × 4 と違う、
    /// 辺が 1 未満なら ArgumentException。
    /// </summary>
    public static byte[] ScaleRgbaNearest(byte[] rgba, int sourceSize, int targetSize)
    {
        if (sourceSize < 1)
            throw new ArgumentException($"元の辺は 1 以上にしてください: {sourceSize}", nameof(sourceSize));
        if (targetSize < 1)
            throw new ArgumentException($"拡大後の辺は 1 以上にしてください: {targetSize}", nameof(targetSize));
        if (targetSize % sourceSize != 0)
            throw new ArgumentException($"拡大後の辺 {targetSize} は元の辺 {sourceSize} の整数倍にしてください。", nameof(targetSize));
        if (rgba.Length != sourceSize * sourceSize * 4)
            throw new ArgumentException($"rgba の長さは {sourceSize * sourceSize * 4} バイトです: {rgba.Length}", nameof(rgba));

        int factor = targetSize / sourceSize;
        var result = new byte[targetSize * targetSize * 4];
        for (int y = 0; y < targetSize; y++)
        {
            for (int x = 0; x < targetSize; x++)
            {
                int src = ((y / factor) * sourceSize + x / factor) * 4;
                int dst = (y * targetSize + x) * 4;
                Array.Copy(rgba, src, result, dst, 4);
            }
        }
        return result;
    }

    /// <summary>
    /// atlas の RGBA 画素列（AtlasSize × AtlasSize × 4 バイト、行優先）。
    /// 模様のセルは <see cref="BuildPixels"/> の値 b を (b, b, b, 255) にし、使わないセルは (232, 232, 232, 255)。
    /// arts[i] はセル <c>Patterns.Length + i</c> に、辺を <see cref="TileSize"/> へ <see cref="ScaleRgbaNearest"/> で拡大して置く。
    /// arts が <see cref="ArtCapacity"/> を超える、辺が 16・32・64 でない、Rgba の長さが 辺 × 辺 × 4 と違う、
    /// 名前が不正、名前が重複なら ArgumentException。
    /// </summary>
    public static byte[] BuildRgba(IReadOnlyList<ArtTile> arts)
    {
        if (arts.Count > ArtCapacity)
            throw new ArgumentException($"絵は全部で最大 {ArtCapacity} 個です: {arts.Count}", nameof(arts));

        var seen = new HashSet<string>(StringComparer.Ordinal);
        foreach (ArtTile art in arts)
        {
            if (!ArtCanvas.IsAllowedSize(art.Size))
                throw new ArgumentException($"絵の辺は 16・32・64 のいずれかです: {art.Name} ({art.Size})", nameof(arts));
            if (art.Rgba is null || art.Rgba.Length != art.Size * art.Size * 4)
                throw new ArgumentException($"絵の Rgba は {art.Size * art.Size * 4} バイトです: {art.Name}", nameof(arts));
            if (!ArtNames.IsValid(art.Name))
                throw new ArgumentException($"絵の名前が不正です: {art.Name}", nameof(arts));
            if (!seen.Add(art.Name))
                throw new ArgumentException($"絵の名前が重複しています: {art.Name}", nameof(arts));
        }

        // 模様と未使用セルは、1 画素 1 バイトの乗数 atlas を灰色の RGBA に広げる。
        byte[] gray = BuildPixels();
        var rgba = new byte[AtlasSize * AtlasSize * 4];
        for (int i = 0; i < gray.Length; i++)
        {
            byte b = gray[i];
            rgba[i * 4] = b;
            rgba[i * 4 + 1] = b;
            rgba[i * 4 + 2] = b;
            rgba[i * 4 + 3] = 255;
        }

        for (int i = 0; i < arts.Count; i++)
        {
            int index = ProceduralTile.Patterns.Length + i;
            int col = index % Columns;
            int row = index / Columns;
            byte[] scaled = ScaleRgbaNearest(arts[i].Rgba, arts[i].Size, TileSize);
            for (int y = 0; y < TileSize; y++)
            {
                int dst = ((row * TileSize + y) * AtlasSize + col * TileSize) * 4;
                Array.Copy(scaled, y * TileSize * 4, rgba, dst, TileSize * 4);
            }
        }
        return rgba;
    }

    /// <summary>
    /// 絵のセルの R, G, B を Round(v / Gain) に割り戻した新しい配列を返す（入力は変えない）。
    /// 材質の AlbedoColor に Gain(1.10) が掛かるので、Godot へ渡す直前に絵が明るくならないよう打ち消す。
    /// A と絵以外のセルは変えない。rgba の長さが違う、artCount が 0..<see cref="ArtCapacity"/> の外なら ArgumentException。
    /// </summary>
    public static byte[] ScaleArtCellsForGain(byte[] rgba, int artCount)
    {
        if (rgba.Length != AtlasSize * AtlasSize * 4)
            throw new ArgumentException($"rgba の長さが不正です: {rgba.Length}", nameof(rgba));
        if (artCount < 0 || artCount > ArtCapacity)
            throw new ArgumentException($"artCount は 0 から {ArtCapacity} の範囲です: {artCount}", nameof(artCount));

        byte[] result = (byte[])rgba.Clone();
        for (int i = 0; i < artCount; i++)
        {
            int index = ProceduralTile.Patterns.Length + i;
            int col = index % Columns;
            int row = index / Columns;
            for (int y = 0; y < TileSize; y++)
            {
                for (int x = 0; x < TileSize; x++)
                {
                    int p = ((row * TileSize + y) * AtlasSize + col * TileSize + x) * 4;
                    for (int c = 0; c < 3; c++)
                        result[p + c] = (byte)Math.Round(rgba[p + c] / ProceduralTile.Gain, MidpointRounding.AwayFromZero);
                }
            }
        }
        return result;
    }
}
