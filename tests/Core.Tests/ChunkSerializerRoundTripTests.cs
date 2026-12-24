using SandBox.Core;
using Xunit;

namespace Core.Tests;

// 保存して読み直したとき、全セルの ID が元の入力と一致することを確かめる（既存テストは部分的な確認のみ）。
public class ChunkSerializerRoundTripTests
{
    [Fact]
    public void RoundTrip_AllAir_ReadsBackAllAir()
    {
        var reg = new BlockRegistry();
        var chunk = new Chunk(new ChunkPos(2, -3));

        var ser = new ChunkSerializer();
        var result = ser.Deserialize(ser.Serialize(chunk, reg), new ChunkPos(2, -3), reg);

        Assert.False(result.Corrupt);
        Assert.NotNull(result.Chunk);
        var mismatches = new List<(int x, int y, int z, ushort id)>();
        for (int y = 0; y < Chunk.Height; y++)
        for (int z = 0; z < Chunk.SizeXZ; z++)
        for (int x = 0; x < Chunk.SizeXZ; x++)
        {
            var id = result.Chunk!.Get(x, y, z);
            if (id != 0) mismatches.Add((x, y, z, id));
        }
        Assert.Empty(mismatches);
    }

    [Fact]
    public void RoundTrip_AllSameBlock_ReadsBackSameId()
    {
        var reg = new BlockRegistry();
        var stone = reg.Register(new BlockDefinition("base:stone", true, default));
        var chunk = new Chunk(new ChunkPos(2, -3));
        for (int y = 0; y < Chunk.Height; y++)
        for (int z = 0; z < Chunk.SizeXZ; z++)
        for (int x = 0; x < Chunk.SizeXZ; x++)
            chunk.Set(x, y, z, stone);

        var ser = new ChunkSerializer();
        var result = ser.Deserialize(ser.Serialize(chunk, reg), new ChunkPos(2, -3), reg);

        Assert.False(result.Corrupt);
        Assert.NotNull(result.Chunk);
        var mismatches = new List<(int x, int y, int z, ushort id)>();
        for (int y = 0; y < Chunk.Height; y++)
        for (int z = 0; z < Chunk.SizeXZ; z++)
        for (int x = 0; x < Chunk.SizeXZ; x++)
        {
            var id = result.Chunk!.Get(x, y, z);
            if (id != stone) mismatches.Add((x, y, z, id));
        }
        Assert.Empty(mismatches);
    }

    [Fact]
    public void RoundTrip_BlockAtBottomRow_KeepsId()
    {
        var reg = new BlockRegistry();
        var stone = reg.Register(new BlockDefinition("base:stone", true, default));
        var chunk = new Chunk(new ChunkPos(2, -3));
        chunk.Set(5, 0, 5, stone);

        var ser = new ChunkSerializer();
        var result = ser.Deserialize(ser.Serialize(chunk, reg), new ChunkPos(2, -3), reg);

        Assert.False(result.Corrupt);
        Assert.NotNull(result.Chunk);
        Assert.Equal(stone, result.Chunk!.Get(5, 0, 5));
    }
}
