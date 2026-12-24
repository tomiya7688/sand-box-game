using SandBox.Core.Art;

namespace Core.Tests;

// PngHeader.TryReadSize（PNG 先頭の IHDR から寸法を読む）を守る。バイト列はテスト内で組み立てる。
public class PngHeaderTests
{
    // 正しい署名 8 バイト。
    private static readonly byte[] ValidSignature = [0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A];

    // 署名・IHDR（長さ 13、型 "IHDR"、幅、高さ、残りのフィールド、CRC）から成る PNG 先頭のバイト列を作る。
    private static byte[] BuildPng(uint width, uint height, string chunkType = "IHDR", uint chunkLength = 13)
    {
        var bytes = new List<byte>();
        bytes.AddRange(ValidSignature);
        AddUInt32(bytes, chunkLength);
        bytes.AddRange(System.Text.Encoding.ASCII.GetBytes(chunkType));
        AddUInt32(bytes, width);
        AddUInt32(bytes, height);
        // ビット深度 8、カラータイプ 6（RGBA）、圧縮 0、フィルタ 0、インターレース 0。
        bytes.AddRange([8, 6, 0, 0, 0]);
        // CRC（このテストでは検証しないのでダミー）。
        AddUInt32(bytes, 0);
        return bytes.ToArray();
    }

    private static void AddUInt32(List<byte> bytes, uint value)
    {
        bytes.Add((byte)(value >> 24));
        bytes.Add((byte)(value >> 16));
        bytes.Add((byte)(value >> 8));
        bytes.Add((byte)value);
    }

    [Fact]
    public void ValidIhdr_4096x4096_ReadsBothSides()
    {
        bool ok = PngHeader.TryReadSize(BuildPng(4096, 4096), out int width, out int height);

        Assert.True(ok);
        Assert.Equal(4096, width);
        Assert.Equal(4096, height);
    }

    [Fact]
    public void ValidIhdr_1x1_ReadsBothSides()
    {
        bool ok = PngHeader.TryReadSize(BuildPng(1, 1), out int width, out int height);

        Assert.True(ok);
        Assert.Equal(1, width);
        Assert.Equal(1, height);
    }

    [Fact]
    public void ValidIhdr_NonSquare_ReadsWidthAndHeightInOrder()
    {
        bool ok = PngHeader.TryReadSize(BuildPng(8192, 3), out int width, out int height);

        Assert.True(ok);
        Assert.Equal(8192, width);
        Assert.Equal(3, height);
    }

    [Fact]
    public void WrongSignature_ReturnsFalse()
    {
        byte[] bytes = BuildPng(16, 16);
        bytes[1] = 0x00; // "PNG" の P を壊す。

        bool ok = PngHeader.TryReadSize(bytes, out int width, out int height);

        Assert.False(ok);
        Assert.Equal(0, width);
        Assert.Equal(0, height);
    }

    [Fact]
    public void TooShort_ReturnsFalse()
    {
        byte[] full = BuildPng(16, 16);
        byte[] truncated = full[..23];

        bool ok = PngHeader.TryReadSize(truncated, out int width, out int height);

        Assert.False(ok);
        Assert.Equal(0, width);
        Assert.Equal(0, height);
    }

    [Fact]
    public void PngHeader_TruncatedAt23Bytes_ReturnsFalse()
    {
        // 24 バイト未満は IHDR の高さの最後の 1 バイトが欠けるので false（実装の境界 MinimumLength = 24）。
        byte[] full = BuildPng(16, 16);
        byte[] truncated = full[..23];

        bool ok = PngHeader.TryReadSize(truncated, out int width, out int height);

        Assert.False(ok);
        Assert.Equal(0, width);
        Assert.Equal(0, height);
    }

    [Fact]
    public void TruncatedInsideSignature_ReturnsFalse()
    {
        byte[] full = BuildPng(16, 16);
        byte[] truncated = full[..5];

        bool ok = PngHeader.TryReadSize(truncated, out int width, out int height);

        Assert.False(ok);
        Assert.Equal(0, width);
        Assert.Equal(0, height);
    }

    [Fact]
    public void TruncatedInsideWidth_ReturnsFalse()
    {
        byte[] full = BuildPng(16, 16);
        byte[] truncated = full[..18];

        bool ok = PngHeader.TryReadSize(truncated, out int width, out int height);

        Assert.False(ok);
        Assert.Equal(0, width);
        Assert.Equal(0, height);
    }

    [Fact]
    public void EmptyArray_ReturnsFalse()
    {
        bool ok = PngHeader.TryReadSize([], out int width, out int height);

        Assert.False(ok);
        Assert.Equal(0, width);
        Assert.Equal(0, height);
    }

    [Fact]
    public void FirstChunkNotIhdr_ReturnsFalse()
    {
        byte[] bytes = BuildPng(16, 16, chunkType: "IDAT");

        bool ok = PngHeader.TryReadSize(bytes, out int width, out int height);

        Assert.False(ok);
        Assert.Equal(0, width);
        Assert.Equal(0, height);
    }

    [Fact]
    public void IhdrLengthNot13_ReturnsFalse()
    {
        byte[] bytes = BuildPng(16, 16, chunkLength: 12);

        bool ok = PngHeader.TryReadSize(bytes, out int width, out int height);

        Assert.False(ok);
        Assert.Equal(0, width);
        Assert.Equal(0, height);
    }

    [Fact]
    public void ZeroDimension_ReturnsFalse()
    {
        bool ok = PngHeader.TryReadSize(BuildPng(0, 16), out int width, out int height);

        Assert.False(ok);
        Assert.Equal(0, width);
        Assert.Equal(0, height);
    }

    [Fact]
    public void Null_ReturnsFalse()
    {
        bool ok = PngHeader.TryReadSize(null!, out int width, out int height);

        Assert.False(ok);
        Assert.Equal(0, width);
        Assert.Equal(0, height);
    }
}
