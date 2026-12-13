using System.IO.Compression;
using System.Security.Cryptography;
using SandBox.Core.Art;

namespace Core.Tests;

// PngEncoder（圧縮なしの決定的な PNG 書き出し）を守る。
// 期待する SHA-256 は移植元 png_export.rs を Python で書き写して得た値（Rust の実行結果ではない）。
public class PngEncoderTests
{
    private static string Sha256Hex(byte[] data) =>
        Convert.ToHexString(SHA256.HashData(data)).ToLowerInvariant();

    private static byte[] EmptyRgba() => new byte[16 * 16 * 4];

    private static void Put(byte[] rgba, int width, int x, int y, byte r, byte g, byte b, byte a)
    {
        int i = (y * width + x) * 4;
        rgba[i] = r;
        rgba[i + 1] = g;
        rgba[i + 2] = b;
        rgba[i + 3] = a;
    }

    private static byte[] ThreePixelRgba()
    {
        var rgba = EmptyRgba();
        Put(rgba, 16, 0, 0, 255, 0, 0, 255);
        Put(rgba, 16, 1, 0, 10, 20, 30, 128);
        Put(rgba, 16, 2, 1, 7, 8, 9, 0);
        return rgba;
    }

    // テスト側で独立に書いたビット単位の CRC-32（IEEE、反転多項式 0xEDB88320）。
    private static uint BitwiseCrc32(byte[] data, int offset, int count)
    {
        uint crc = 0xFFFFFFFFu;
        for (int i = offset; i < offset + count; i++)
        {
            crc ^= data[i];
            for (int bit = 0; bit < 8; bit++)
            {
                crc = (crc & 1) != 0 ? (crc >> 1) ^ 0xEDB88320u : crc >> 1;
            }
        }
        return ~crc;
    }

    private static uint ReadBe32(byte[] data, int offset) =>
        ((uint)data[offset] << 24) | ((uint)data[offset + 1] << 16) | ((uint)data[offset + 2] << 8) | data[offset + 3];

    private sealed record StoredBlock(bool Final, int Length);

    private sealed record Decoded(int Width, int Height, byte[][] Rows, List<StoredBlock> Blocks, byte[] Scanlines, byte[] IdatData);

    // Rust の decode の写し。署名・各チャンクの長さと CRC・IHDR・stored ブロック・Adler-32 を確認する。
    private static Decoded Decode(byte[] png)
    {
        byte[] signature = { 0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A };
        Assert.True(png.Length >= 8 + 12 + 12, "too short");
        Assert.Equal(signature, png[..8]);

        var idat = new List<byte>();
        int pos = 8;
        int width = 0, height = 0;
        var types = new List<string>();
        while (pos < png.Length)
        {
            Assert.True(pos + 12 <= png.Length, "truncated chunk");
            int length = (int)ReadBe32(png, pos);
            Assert.True(pos + 12 + length <= png.Length, "chunk length overruns");
            string type = System.Text.Encoding.ASCII.GetString(png, pos + 4, 4);
            // CRC は種別とデータを対象にする。
            uint expectedCrc = BitwiseCrc32(png, pos + 4, 4 + length);
            Assert.Equal(expectedCrc, ReadBe32(png, pos + 8 + length));
            types.Add(type);
            if (type == "IHDR")
            {
                Assert.Equal(13, length);
                width = (int)ReadBe32(png, pos + 8);
                height = (int)ReadBe32(png, pos + 12);
                Assert.Equal(new byte[] { 8, 6, 0, 0, 0 }, png[(pos + 16)..(pos + 21)]);
            }
            else if (type == "IDAT")
            {
                idat.AddRange(png[(pos + 8)..(pos + 8 + length)]);
            }
            pos += 12 + length;
        }
        Assert.Equal(png.Length, pos);
        Assert.Equal("IHDR", types[0]);
        Assert.Equal("IEND", types[^1]);

        byte[] z = idat.ToArray();
        Assert.Equal(0x78, z[0]);
        Assert.Equal(0x01, z[1]);
        // zlib ヘッダ（78 01）は 31 の倍数でなければならない。
        Assert.Equal(0, ((z[0] << 8) | z[1]) % 31);

        var blocks = new List<StoredBlock>();
        var scan = new List<byte>();
        int p = 2;
        while (true)
        {
            byte header = z[p];
            bool final = header == 1;
            Assert.True(header == 0 || header == 1, "not a stored block");
            int len = z[p + 1] | (z[p + 2] << 8);
            int nlen = z[p + 3] | (z[p + 4] << 8);
            Assert.Equal(len, (~nlen) & 0xFFFF);
            scan.AddRange(z[(p + 5)..(p + 5 + len)]);
            blocks.Add(new StoredBlock(final, len));
            p += 5 + len;
            if (final)
            {
                break;
            }
        }
        // 末尾は Adler-32（big-endian）だけが残る。
        Assert.Equal(z.Length, p + 4);
        byte[] scanlines = scan.ToArray();
        Assert.Equal(BitwiseAdler32(scanlines), ReadBe32(z, p));

        int stride = 1 + width * 4;
        Assert.Equal(stride * height, scanlines.Length);
        var rows = new byte[height][];
        for (int y = 0; y < height; y++)
        {
            Assert.Equal(0, scanlines[y * stride]);
            rows[y] = scanlines[(y * stride + 1)..((y + 1) * stride)];
        }
        return new Decoded(width, height, rows, blocks, scanlines, z);
    }

    // テスト側で独立に書いた Adler-32。
    private static uint BitwiseAdler32(byte[] data)
    {
        uint a = 1, b = 0;
        foreach (byte value in data)
        {
            a = (a + value) % 65521;
            b = (b + a) % 65521;
        }
        return (b << 16) | a;
    }

    // ZLibStream で IDAT を展開した結果。
    private static byte[] Inflate(byte[] zlibData)
    {
        using var input = new MemoryStream(zlibData);
        using var zlib = new ZLibStream(input, CompressionMode.Decompress);
        using var output = new MemoryStream();
        zlib.CopyTo(output);
        return output.ToArray();
    }

    [Fact]
    public void Encode_Empty16x16_MatchesGoldenSha256()
    {
        byte[] png = PngEncoder.Encode(EmptyRgba(), 16, 16);

        Assert.Equal(1108, png.Length);
        Assert.Equal("2421830f1863f748041852866ed2b2aa94bac8b28e0a5f79d302387a71a6b770", Sha256Hex(png));
    }

    [Fact]
    public void Encode_Empty16x16_ChunkLayout()
    {
        byte[] png = PngEncoder.Encode(EmptyRgba(), 16, 16);

        Assert.Equal(new byte[] { 0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A }, png[..8]);
        Assert.Equal(new byte[] { 0x00, 0x00, 0x00, 0x0D }, png[8..12]);
        Assert.Equal("IHDR", System.Text.Encoding.ASCII.GetString(png, 12, 4));
        Assert.Equal(new byte[] { 0, 0, 0, 0x10, 0, 0, 0, 0x10 }, png[16..24]);
        Assert.Equal(new byte[] { 0x08, 0x06, 0x00, 0x00, 0x00 }, png[24..29]);
        Assert.Equal(new byte[] { 0x1F, 0xF3, 0xFF, 0x61 }, png[29..33]);
        // IDAT: 長さ 1051、データ先頭は zlib ヘッダ、最終ブロック（長さ 1040）、Adler-32。
        Assert.Equal(new byte[] { 0x00, 0x00, 0x04, 0x1B }, png[33..37]);
        Assert.Equal("IDAT", System.Text.Encoding.ASCII.GetString(png, 37, 4));
        Assert.Equal(new byte[] { 0x78, 0x01 }, png[41..43]);
        Assert.Equal(new byte[] { 0x01, 0x10, 0x04, 0xEF, 0xFB }, png[43..48]);
        // IDAT データの末尾 4 バイト（CRC の直前）が Adler-32。
        int idatEnd = 41 + 1051;
        Assert.Equal(new byte[] { 0x04, 0x10, 0x00, 0x01 }, png[(idatEnd - 4)..idatEnd]);
        Assert.Equal(
            new byte[] { 0x00, 0x00, 0x00, 0x00, 0x49, 0x45, 0x4E, 0x44, 0xAE, 0x42, 0x60, 0x82 },
            png[^12..]);
    }

    [Fact]
    public void Encode_ThreePixels_MatchesGoldenSha256()
    {
        byte[] png = PngEncoder.Encode(ThreePixelRgba(), 16, 16);

        Assert.Equal(1108, png.Length);
        Assert.Equal("2de0950ad30922162517a0b668e8428b628d080d09c6126efecd44df6bd477a8", Sha256Hex(png));
    }

    [Fact]
    public void Encode_RoundTripsSizeAlphaAndHiddenColor()
    {
        Decoded decoded = Decode(PngEncoder.Encode(ThreePixelRgba(), 16, 16));

        Assert.Equal(16, decoded.Width);
        Assert.Equal(16, decoded.Height);
        Assert.Equal(new byte[] { 255, 0, 0, 255 }, decoded.Rows[0][0..4]);
        Assert.Equal(new byte[] { 10, 20, 30, 128 }, decoded.Rows[0][4..8]);
        // 透明画素の隠れた RGB もそのまま残る。
        Assert.Equal(new byte[] { 7, 8, 9, 0 }, decoded.Rows[1][8..12]);
        Assert.Equal(new byte[] { 0, 0, 0, 0 }, decoded.Rows[1][0..4]);
    }

    [Fact]
    public void Encode_Large200x100_SpansTwoStoredBlocks()
    {
        const int width = 200;
        const int height = 100;
        var rgba = new byte[width * height * 4];
        for (int y = 0; y < height; y++)
        {
            for (int x = 0; x < width; x++)
            {
                Put(rgba, width, x, y, (byte)x, (byte)y, (byte)(x ^ y), 200);
            }
        }

        byte[] png = PngEncoder.Encode(rgba, width, height);

        Assert.Equal(80173, png.Length);
        Assert.Equal("26f208d849ec8395ded093f63997d8b542c8970b19182621af0437d060056fcd", Sha256Hex(png));

        Decoded decoded = Decode(png);
        Assert.Equal(2, decoded.Blocks.Count);
        Assert.Equal(new StoredBlock(false, 65535), decoded.Blocks[0]);
        Assert.Equal(new StoredBlock(true, 14565), decoded.Blocks[1]);
        Assert.Equal(width, decoded.Width);
        Assert.Equal(height, decoded.Height);
        for (int y = 0; y < height; y++)
        {
            Assert.Equal(rgba[(y * width * 4)..((y + 1) * width * 4)], decoded.Rows[y]);
        }

        // ZLibStream で展開した結果が、走査線の列（80100 バイト）と一致する。
        byte[] inflated = Inflate(decoded.IdatData);
        Assert.Equal(80100, inflated.Length);
        Assert.Equal(decoded.Scanlines, inflated);
    }

    [Fact]
    public void Encode_Canvas_UsesCompositeAndMatchesGolden()
    {
        var canvas = new ArtCanvas(16);
        canvas.Paint(0, 0, new ArtColor(255, 0, 0, 255));
        canvas.Paint(15, 15, new ArtColor(0, 0, 255, 128));

        byte[] first = PngEncoder.Encode(canvas);
        byte[] second = PngEncoder.Encode(canvas);

        Assert.Equal(1108, first.Length);
        Assert.Equal("33ce3a19887c5c5adf5e993360d078baea978eab6c6fe0b7bbf2492b9f9d547c", Sha256Hex(first));
        Assert.Equal(first, second);
    }

    [Fact]
    public void Encode_Canvas_TransparentPixelsHaveZeroRgb()
    {
        var canvas = new ArtCanvas(16);
        canvas.Paint(3, 3, new ArtColor(9, 9, 9, 0));
        canvas.AddLayer("layer2");
        canvas.SetLayerVisible(false);
        canvas.Paint(4, 4, new ArtColor(255, 0, 0, 255));

        Decoded decoded = Decode(PngEncoder.Encode(canvas));

        int transparentCount = 0;
        for (int y = 0; y < 16; y++)
        {
            for (int x = 0; x < 16; x++)
            {
                byte[] pixel = decoded.Rows[y][(x * 4)..(x * 4 + 4)];
                if (pixel[3] == 0)
                {
                    transparentCount++;
                    Assert.Equal(new byte[] { 0, 0, 0, 0 }, pixel);
                }
            }
        }
        // 非表示レイヤーの赤は合成に出ないので、全画素が透明。
        Assert.Equal(256, transparentCount);
        Assert.Equal(new byte[] { 0, 0, 0, 0 }, decoded.Rows[4][16..20]);
    }

    [Theory]
    [InlineData(16, 16, 1023)]
    [InlineData(0, 16, 0)]
    [InlineData(16, 0, 0)]
    [InlineData(-1, 1, 4)]
    public void Encode_InvalidArguments_Throw(int width, int height, int length)
    {
        Assert.ThrowsAny<ArgumentException>(() => PngEncoder.Encode(new byte[length], width, height));
    }

    [Fact]
    public void Crc32_KnownVector()
    {
        // 標準のチェック値。
        Assert.Equal(0xCBF43926u, PngEncoder.Crc32("123456789"u8));
    }

    [Fact]
    public void Adler32_KnownVector()
    {
        Assert.Equal(0x11E60398u, PngEncoder.Adler32("Wikipedia"u8));
    }
}
