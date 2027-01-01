using SandBox.Core;
using Xunit;

namespace Core.Tests;

// gzip の末尾（フッター）切れの扱いを固定する（Issue #412）。
// 本体の途中で切れたものも、フッターだけ切れたものも壊れ扱いにする。
public class GzipFooterTruncationTests
{
    // gzip のフッターは CRC32 と ISIZE の 8 バイト
    private const int GzipFooterBytes = 8;

    // 圧縮後の本体が十分大きくなるように、ブロックを散らして置いたチャンクを作る
    private static (byte[] bytes, BlockRegistry reg, ChunkPos pos) SerializeNoisyChunk()
    {
        var reg = new BlockRegistry();
        var ids = new ushort[8];
        for (int i = 0; i < ids.Length; i++)
            ids[i] = reg.Register(new BlockDefinition($"base:n{i}", true, default));

        var pos = new ChunkPos(3, -5);
        var chunk = new Chunk(pos);
        var rng = new Random(12345);
        for (int y = 0; y < Chunk.Height; y++)
        for (int z = 0; z < Chunk.SizeXZ; z++)
        for (int x = 0; x < Chunk.SizeXZ; x++)
            chunk.Set(x, y, z, ids[rng.Next(ids.Length)]);

        var bytes = new ChunkSerializer().Serialize(chunk, reg);
        return (bytes, reg, pos);
    }

    [Fact]
    public void ValidChunk_RoundTrips()
    {
        var (bytes, reg, pos) = SerializeNoisyChunk();

        var result = new ChunkSerializer().Deserialize(bytes, pos, reg);

        Assert.False(result.Corrupt);
        Assert.NotNull(result.Chunk);
        Assert.Equal(pos, result.Chunk!.Pos);
    }

    [Fact]
    public void TruncatedGzipFooter_IsRejectedAsCorrupt()
    {
        var (bytes, reg, pos) = SerializeNoisyChunk();
        var cut = bytes[..^GzipFooterBytes];

        var result = new ChunkSerializer().Deserialize(cut, pos, reg);

        Assert.True(result.Corrupt);
        Assert.Null(result.Chunk);
    }

    [Fact]
    public void TruncatedGzipFooterFollowedByExtraByte_IsRejectedAsCorrupt()
    {
        var (bytes, reg, pos) = SerializeNoisyChunk();
        // 終端（8 バイト）の後ろ半分を切り、余分な 1 バイトを足す
        byte[] broken = [.. bytes[..^(GzipFooterBytes / 2)], 0x00];

        var result = new ChunkSerializer().Deserialize(broken, pos, reg);

        Assert.True(result.Corrupt);
        Assert.Null(result.Chunk);
    }

    [Fact]
    public void ChunkTruncatedInMiddleOfCompressedBody_IsRejectedAsCorrupt()
    {
        var (bytes, reg, pos) = SerializeNoisyChunk();
        var cut = bytes[..(bytes.Length / 2)];

        var result = new ChunkSerializer().Deserialize(cut, pos, reg);

        Assert.True(result.Corrupt);
        Assert.Null(result.Chunk);
    }

    // Issue #193: フッターの一部だけが欠けたものも壊れ扱いにする
    [Theory]
    [InlineData(1)]
    [InlineData(2)]
    [InlineData(4)]
    public void PartlyTruncatedGzipFooter_IsRejectedAsCorrupt(int cutBytes)
    {
        var (bytes, reg, pos) = SerializeNoisyChunk();

        var result = new ChunkSerializer().Deserialize(bytes[..^cutBytes], pos, reg);

        Assert.True(result.Corrupt);
        Assert.Null(result.Chunk);
    }
}
