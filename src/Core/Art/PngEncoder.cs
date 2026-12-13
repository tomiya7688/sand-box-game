namespace SandBox.Core.Art;

// RGBA 8bit の PNG を書き出す。移植元 png_export.rs の to_png に当たる。
// IDAT は圧縮なし（stored）の deflate ブロックで書くので、出力は環境によらずバイト単位で同じになる。
public static class PngEncoder
{
    // PNG の署名。
    private static readonly byte[] Signature = { 0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A };

    // stored ブロック 1 つに入れられるデータの最大バイト数。
    private const int MaxStoredBlock = 65535;

    // RGBA（行優先、画素ごとに R,G,B,A）をそのまま PNG にする。透明画素の RGB も触らない。
    public static byte[] Encode(byte[] rgba, int width, int height)
    {
        ArgumentNullException.ThrowIfNull(rgba);
        if (width < 1)
        {
            throw new ArgumentOutOfRangeException(nameof(width), "width must be at least 1");
        }
        if (height < 1)
        {
            throw new ArgumentOutOfRangeException(nameof(height), "height must be at least 1");
        }
        long expected = (long)width * height * 4;
        if (rgba.Length != expected)
        {
            throw new ArgumentException($"rgba length must be {expected}, was {rgba.Length}", nameof(rgba));
        }

        // 各行の先頭にフィルタ種別 0（なし）を置いた走査線の列。
        int stride = width * 4;
        var scanlines = new byte[(stride + 1) * height];
        for (int y = 0; y < height; y++)
        {
            Buffer.BlockCopy(rgba, y * stride, scanlines, y * (stride + 1) + 1, stride);
        }

        using var output = new MemoryStream();
        output.Write(Signature);

        var ihdr = new byte[13];
        WriteBe32(ihdr, 0, (uint)width);
        WriteBe32(ihdr, 4, (uint)height);
        ihdr[8] = 8; // ビット深度
        ihdr[9] = 6; // カラータイプ: RGBA
        ihdr[10] = 0; // 圧縮方式
        ihdr[11] = 0; // フィルタ方式
        ihdr[12] = 0; // インターレースなし
        WriteChunk(output, "IHDR"u8, ihdr);
        WriteChunk(output, "IDAT"u8, ZlibStored(scanlines));
        WriteChunk(output, "IEND"u8, ReadOnlySpan<byte>.Empty);
        return output.ToArray();
    }

    // 合成結果を 辺 canvas.Size の PNG にする。
    public static byte[] Encode(ArtCanvas canvas)
    {
        ArgumentNullException.ThrowIfNull(canvas);
        return Encode(canvas.CompositeRgba(), canvas.Size, canvas.Size);
    }

    // CRC-32（PNG 用、反転多項式 0xEDB88320）。
    internal static uint Crc32(ReadOnlySpan<byte> data)
    {
        uint crc = 0xFFFFFFFFu;
        foreach (byte value in data)
        {
            crc ^= value;
            for (int bit = 0; bit < 8; bit++)
            {
                crc = (crc & 1) != 0 ? (crc >> 1) ^ 0xEDB88320u : crc >> 1;
            }
        }
        return ~crc;
    }

    // Adler-32（zlib 用）。
    internal static uint Adler32(ReadOnlySpan<byte> data)
    {
        const uint modulus = 65521;
        uint a = 1;
        uint b = 0;
        foreach (byte value in data)
        {
            a = (a + value) % modulus;
            b = (b + a) % modulus;
        }
        return (b << 16) | a;
    }

    // zlib ヘッダ + stored ブロックの列 + Adler-32（big-endian）。
    private static byte[] ZlibStored(byte[] data)
    {
        using var stream = new MemoryStream();
        stream.WriteByte(0x78);
        stream.WriteByte(0x01);

        int offset = 0;
        do
        {
            int length = Math.Min(MaxStoredBlock, data.Length - offset);
            bool final = offset + length >= data.Length;
            stream.WriteByte(final ? (byte)1 : (byte)0);
            stream.WriteByte((byte)(length & 0xFF));
            stream.WriteByte((byte)(length >> 8));
            ushort complement = (ushort)~length;
            stream.WriteByte((byte)(complement & 0xFF));
            stream.WriteByte((byte)(complement >> 8));
            stream.Write(data, offset, length);
            offset += length;
        }
        while (offset < data.Length);

        var adler = new byte[4];
        WriteBe32(adler, 0, Adler32(data));
        stream.Write(adler);
        return stream.ToArray();
    }

    // チャンク: [長さ BE32][種別][データ][CRC32 BE32]。CRC は種別とデータが対象。
    private static void WriteChunk(Stream output, ReadOnlySpan<byte> type, ReadOnlySpan<byte> data)
    {
        var buffer = new byte[4];
        WriteBe32(buffer, 0, (uint)data.Length);
        output.Write(buffer);
        output.Write(type);
        output.Write(data);

        var crcInput = new byte[type.Length + data.Length];
        type.CopyTo(crcInput);
        data.CopyTo(crcInput.AsSpan(type.Length));
        WriteBe32(buffer, 0, Crc32(crcInput));
        output.Write(buffer);
    }

    private static void WriteBe32(byte[] buffer, int offset, uint value)
    {
        buffer[offset] = (byte)(value >> 24);
        buffer[offset + 1] = (byte)(value >> 16);
        buffer[offset + 2] = (byte)(value >> 8);
        buffer[offset + 3] = (byte)value;
    }
}
