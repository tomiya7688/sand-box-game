using SandBox.Core;
using Xunit;

namespace Core.Tests;

// チャンク読み込みの不正入力の境界を、現在の挙動どおりに固定する（ファイルは書かない。バイト列だけで扱う）。
public class ChunkSerializerEdgeTests
{
    private static readonly ChunkPos Pos = new(2, -3);

    // SBCH の後ろ（4 バイト）の次が版番号。ChunkSerializer.Serialize の書式に合わせる。
    private const int VersionOffset = 4;

    private static byte[] ValidBytes()
    {
        var reg = new BlockRegistry();
        var stone = reg.Register(new BlockDefinition("t:stone", true, default));
        var chunk = new Chunk(Pos);
        // 中身を散らして、圧縮後も十分な長さになるようにする
        for (int x = 0; x < Chunk.SizeXZ; x++)
            for (int z = 0; z < Chunk.SizeXZ; z++)
                if ((x * 7 + z * 3) % 5 == 0) chunk.Set(x, x % Chunk.Height, z, stone);
        return new ChunkSerializer().Serialize(chunk, reg);
    }

    [Fact]
    public void UnknownVersion_Zero_IsRejectedAsCorrupt()
    {
        var bytes = ValidBytes();
        bytes[VersionOffset] = 0;

        var result = new ChunkSerializer().Deserialize(bytes, Pos, new BlockRegistry());

        Assert.True(result.Corrupt);
        Assert.Null(result.Chunk);
    }

    [Fact]
    public void UnknownVersion_FutureNumber_IsRejectedAsCorrupt()
    {
        var bytes = ValidBytes();
        bytes[VersionOffset] = 5; // 現在の最新は 4

        var result = new ChunkSerializer().Deserialize(bytes, Pos, new BlockRegistry());

        Assert.True(result.Corrupt);
        Assert.Null(result.Chunk);
    }

    [Fact]
    public void TruncatedGzipStream_IsReportedAsCorrupt_NotThrown()
    {
        var bytes = ValidBytes();
        // ヘッダーは残し、圧縮部の途中で切る
        var truncated = bytes[..(bytes.Length / 2)];

        var result = new ChunkSerializer().Deserialize(truncated, Pos, new BlockRegistry());

        Assert.True(result.Corrupt);
        Assert.Null(result.Chunk);
    }

    [Fact]
    public void EmptyByteArray_IsReportedAsCorrupt_NotThrown()
    {
        var result = new ChunkSerializer().Deserialize(Array.Empty<byte>(), Pos, new BlockRegistry());

        Assert.True(result.Corrupt);
        Assert.Null(result.Chunk);
    }

    // 現在の挙動: 読み込み時に未登録の名前は Air（ID 0）になり、警告が 1 件出る。例外にはならない。
    [Fact]
    public void UnregisteredBlockId_OnLoad_BecomesAirWithWarning()
    {
        var writer = new BlockRegistry();
        var ghost = writer.Register(new BlockDefinition("t:ghost", true, default));
        var chunk = new Chunk(Pos);
        chunk.Set(5, 6, 7, ghost);
        var bytes = new ChunkSerializer().Serialize(chunk, writer);

        var reader = new BlockRegistry(); // t:ghost を登録していない
        var result = new ChunkSerializer().Deserialize(bytes, Pos, reader);

        Assert.False(result.Corrupt);
        Assert.NotNull(result.Chunk);
        Assert.Equal(0, result.Chunk!.Get(5, 6, 7));
        Assert.Single(result.Warnings);
        Assert.Contains("t:ghost", result.Warnings[0]);
    }
}
