namespace SandBox.Core.Art;

/// <summary>
/// atlas に置く絵 1 枚。Name は <c>art:</c> を除いた名前、Size は絵の辺（16・32・64 のいずれか）、
/// Rgba は Size × Size の行優先 RGBA（Size × Size × 4 バイト）。
/// 辺は省略できない（既定値を置くと、32 の絵を黙って 16 として扱ってしまうため）。
/// 検証は <see cref="TextureAtlasLayout.BuildRgba"/> で行う。
/// </summary>
public sealed record ArtTile(string Name, byte[] Rgba, int Size)
{
    // 絵（RGBA 8bit、行優先、長さ width*height*4）を 2×2 に並べた画像を返す（継ぎ目の確認用、純粋関数）。
    // 戻り値は幅・高さが 2 倍で、元の絵を (0,0)(1,0)(0,1)(1,1) の順に置く。入力は変えない。
    // 引数の検査は ArtCanvas.ImportRgba と同じ（null・幅か高さが 1 未満・長さ不一致は例外）。
    public static byte[] Tile2x2(byte[] rgba, int width, int height)
    {
        ArtCanvas.ValidateImport(rgba, width, height);

        int outWidth = width * 2;
        int outHeight = height * 2;
        var result = new byte[OutputLength(width, height)];
        for (int oy = 0; oy < outHeight; oy++)
        {
            int sy = oy % height;
            for (int ox = 0; ox < outWidth; ox++)
            {
                int sx = ox % width;
                Array.Copy(rgba, (sy * width + sx) * 4, result, ((long)oy * outWidth + ox) * 4, 4);
            }
        }
        return result;
    }

    // 2×2 の出力のバイト数。long で計算し、配列の上限を超えたら ArgumentException（int の折り返しで負になるのを防ぐ）。
    internal static int OutputLength(int width, int height)
    {
        long total = 2L * width * 2L * height * 4L;
        if (total > Array.MaxLength)
        {
            throw new ArgumentException($"絵が大きすぎます。2×2 に並べると {total} バイトになり、配列の上限 {Array.MaxLength} バイトを超えます。", nameof(width));
        }
        return (int)total;
    }
}
