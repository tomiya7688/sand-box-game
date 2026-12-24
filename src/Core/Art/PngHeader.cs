namespace SandBox.Core.Art;

// PNG の先頭（署名と IHDR チャンク）だけから寸法を読む。画素はデコードしない。
// デコードの前に寸法を検査するために使う。Godot なしでテストできるように純粋関数にしてある。
public static class PngHeader
{
    // PNG の署名 8 バイト。
    private static readonly byte[] Signature = [0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A];

    // IHDR チャンクのデータ長は仕様で常に 13 バイト。
    private const int IhdrDataLength = 13;

    // 署名（8）+ 長さ（4）+ 型 "IHDR"（4）+ 幅（4）+ 高さ（4）までの長さ。
    private const int MinimumLength = 24;

    // bytes の先頭が PNG の署名で、最初のチャンクが IHDR なら、幅と高さを読んで true を返す。
    // 短い・署名違い・IHDR でない・寸法が 0 以下、のいずれでも false（例外にはしない）。
    // false のとき width と height は 0 になる。
    public static bool TryReadSize(byte[] bytes, out int width, out int height)
    {
        width = 0;
        height = 0;

        if (bytes is null || bytes.Length < MinimumLength)
        {
            return false;
        }

        for (int i = 0; i < Signature.Length; i++)
        {
            if (bytes[i] != Signature[i])
            {
                return false;
            }
        }

        if (ReadBigEndianUInt32(bytes, 8) != IhdrDataLength)
        {
            return false;
        }

        // 型は ASCII の "IHDR"（0x49 0x48 0x44 0x52）。
        if (bytes[12] != 0x49 || bytes[13] != 0x48 || bytes[14] != 0x44 || bytes[15] != 0x52)
        {
            return false;
        }

        uint w = ReadBigEndianUInt32(bytes, 16);
        uint h = ReadBigEndianUInt32(bytes, 20);

        // 仕様上、幅と高さは 1 以上。int に収まらない値も不正として扱う。
        if (w == 0 || h == 0 || w > int.MaxValue || h > int.MaxValue)
        {
            return false;
        }

        width = (int)w;
        height = (int)h;
        return true;
    }

    // 4 バイトを big-endian の符号なし整数として読む。
    private static uint ReadBigEndianUInt32(byte[] bytes, int offset)
    {
        return ((uint)bytes[offset] << 24)
            | ((uint)bytes[offset + 1] << 16)
            | ((uint)bytes[offset + 2] << 8)
            | bytes[offset + 3];
    }
}
