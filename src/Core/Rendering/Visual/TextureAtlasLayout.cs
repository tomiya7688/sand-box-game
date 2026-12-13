using SandBox.Core.Art;

namespace SandBox.Core;

/// <summary>
/// ブロック模様の atlas（4 × 4 の升目、1 升 16 画素、全体 64 × 64）の配置。
/// セル番号は <see cref="ProceduralTile.Patterns"/> の添字に対応する。
/// 出典は docs/superpowers/plans の visual phase 3 計画（Task 2）。
/// </summary>
public static class TextureAtlasLayout
{
    /// <summary>atlas の列数。</summary>
    public const int Columns = 4;

    /// <summary>atlas の行数。</summary>
    public const int Rows = 4;

    /// <summary>1 升の一辺の画素数。</summary>
    public const int TileSize = 16;

    /// <summary>atlas の一辺の画素数。</summary>
    public const int AtlasSize = 64;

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
            throw new ArgumentException($"絵の升は最大 {ArtCapacity} 個です: {artNames.Count}", nameof(artNames));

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
    /// パターン i のタイルを Generate(Patterns[i], AtlasSeed) で作ってセル i に置く。使わないセルは 232（乗数 1.0）。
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
                    pixels[dst] = tile[y * ProceduralTile.Size + x];
                }
            }
        }
        return pixels;
    }
}
