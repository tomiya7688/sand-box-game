using SandBox.Core;
using Xunit;

namespace Core.Tests;

// 負の座標（X が負、または X と Z の両方が負）のチャンクでも、保存して読み直すと同じブロックが同じ局所位置に残ることを確かめる。
// 既存のテストは Z だけが負の座標しか使っていないため、X が負の場合を補う。
public class ChunkSerializerNegativeCoordRoundTripTests
{
    [Theory]
    [InlineData(-1, 0)]
    [InlineData(-4, 7)]
    [InlineData(-3, -2)]
    public void RoundTrip_NegativeChunkCoord_KeepsSameBlockAtSameLocalPos(int cx, int cz)
    {
        var reg = new BlockRegistry();
        var stone = reg.Register(new BlockDefinition("base:stone", true, default));
        var pos = new ChunkPos(cx, cz);
        var chunk = new Chunk(pos);
        chunk.Set(3, 20, 7, stone);

        var ser = new ChunkSerializer();
        var result = ser.Deserialize(ser.Serialize(chunk, reg), pos, reg);

        Assert.False(result.Corrupt);
        Assert.NotNull(result.Chunk);
        Assert.Equal(pos, result.Chunk!.Pos);
        Assert.Equal(stone, result.Chunk!.Get(3, 20, 7));
        // 隣のセルは空気のまま（位置がずれていないことの確認）
        Assert.Equal((ushort)0, result.Chunk!.Get(4, 20, 7));
        Assert.Equal((ushort)0, result.Chunk!.Get(3, 21, 7));
    }
}
