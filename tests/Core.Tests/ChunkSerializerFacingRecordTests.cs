using System.IO.Compression;
using SandBox.Core;
using Xunit;

namespace Core.Tests;

// Issue #72 項目 2: 向きを持つ形のブロックに向きの行が無い保存データ（古い保存、後から facing を足した mod）は、
// North として読み込む。警告は出さない（読むたびに出ないように）。次の保存で向きの行を書く。チャンク全体を破損にしない。
public class ChunkSerializerFacingRecordTests
{
    private const int DoorIndex = (5 * Chunk.SizeXZ + 5) * Chunk.SizeXZ + 5;
    private static readonly ChunkPos Origin = new(0, 0);

    private static (BlockRegistry, Chunk, ushort) DoorChunk()
    {
        var reg = new BlockRegistry();
        var shape = new BlockShape("door", true, new Box(new Vec3(0, 0, 0), new Vec3(1, 1, 1)), Array.Empty<ShapeArm>());
        var door = reg.Register(new BlockDefinition("t:door", false, default, null, shape));
        var chunk = new Chunk(Origin);
        chunk.Set(5, 5, 5, door); // 向きは書かない
        chunk.Set(6, 5, 5, door);
        return (reg, chunk, door);
    }

    [Fact]
    public void V3DoorWithoutFacingRecord_LoadsAsNorthWithoutWarning()
    {
        var (reg, chunk, door) = DoorChunk();
        var ser = new ChunkSerializer();

        var result = ser.Deserialize(ToVersion(ser.Serialize(chunk, reg), 3), Origin, reg);

        Assert.False(result.Corrupt);
        Assert.Equal(door, result.Chunk!.Get(5, 5, 5));
        Assert.Equal(Facing.North, result.Chunk.Facings[DoorIndex]);
        Assert.Equal(Facing.North, result.Chunk.Facings[DoorIndex + 1]);
        Assert.Empty(result.Warnings);
    }

    [Theory]
    [InlineData(1)]
    [InlineData(2)]
    [InlineData(3)]
    public void OldSaveWithoutFacingRecord_RoundTripsWithSameBlocks(byte version)
    {
        var (reg, chunk, _) = DoorChunk();
        var ser = new ChunkSerializer();
        var old = ToVersion(ser.Serialize(chunk, reg), version);

        var first = ser.Deserialize(old, Origin, reg);
        Assert.False(first.Corrupt);
        var second = ser.Deserialize(ser.Serialize(first.Chunk!, reg), Origin, reg);

        Assert.False(second.Corrupt);
        Assert.Empty(second.Warnings);
        for (int y = 0; y < Chunk.Height; y++)
        for (int z = 0; z < Chunk.SizeXZ; z++)
        for (int x = 0; x < Chunk.SizeXZ; x++)
            Assert.Equal(chunk.Get(x, y, z), second.Chunk!.Get(x, y, z));
        Assert.Equal(Facing.North, second.Chunk!.Facings[DoorIndex]);
    }

    // 状態も向きも無い v3 のデータを古い版に書き換える（v2 は向きの節なし、v1 は状態の節もなし）
    private static byte[] ToVersion(byte[] v3, byte version)
    {
        int gzipStart = v3.AsSpan().IndexOf(new byte[] { 0x1F, 0x8B });
        using var body = new MemoryStream();
        using (var gz = new GZipStream(new MemoryStream(v3, gzipStart, v3.Length - gzipStart), CompressionMode.Decompress))
            gz.CopyTo(body);
        // 状態は 0 件。向きの行は落とし、版にある節の件数（0）だけを残す
        const int blockBytes = Chunk.SizeXZ * Chunk.Height * Chunk.SizeXZ * 2;
        int length = blockBytes + (version >= 2 ? 4 : 0) + (version >= 3 ? 4 : 0);
        if (version >= 3) body.GetBuffer().AsSpan(blockBytes + 4, 4).Clear();

        using var ms = new MemoryStream();
        ms.Write(v3, 0, gzipStart);
        using (var gz = new GZipStream(ms, CompressionLevel.Optimal, leaveOpen: true))
            gz.Write(body.GetBuffer(), 0, length);
        var result = ms.ToArray();
        result[4] = version;
        return result;
    }
}
