using SandBox.Core;
using Xunit;

namespace Core.Tests;

// 保存形式の上限値（ブロック ID 65535、受信信号 255、TicksInState の最大と 0）が、保存して読み直しても変わらないことを確かめる。
public class ChunkSerializerEdgeRoundTripTests
{
    [Fact]
    public void RoundTrip_BlockIdMaxUshort_ReadsBackSameId()
    {
        var reg = new BlockRegistry();
        // ID 0 は air。ID 65535 に届くまで登録して、最大の ID を実際に使う。
        ushort last = 0;
        for (int i = 1; i <= ushort.MaxValue; i++)
            last = reg.Register(new BlockDefinition($"base:b{i}", true, default));
        Assert.Equal(ushort.MaxValue, last);

        var chunk = new Chunk(new ChunkPos(2, -3));
        chunk.Set(5, 7, 5, ushort.MaxValue);

        var ser = new ChunkSerializer();
        var result = ser.Deserialize(ser.Serialize(chunk, reg), new ChunkPos(2, -3), reg);

        Assert.False(result.Corrupt);
        Assert.NotNull(result.Chunk);
        Assert.Equal(ushort.MaxValue, result.Chunk!.Get(5, 7, 5));
    }

    [Fact]
    public void RoundTrip_ReceivedSignalMax255_ReadsBackSameSignal()
    {
        var reg = new BlockRegistry();
        var stone = reg.Register(new BlockDefinition("base:stone", true, default));
        var chunk = new Chunk(new ChunkPos(2, -3));
        chunk.Set(5, 7, 5, stone);
        chunk.SetBehaviorState(5, 7, 5, new BlockBehaviorState("idle", 0, false, 255));

        var ser = new ChunkSerializer();
        var result = ser.Deserialize(ser.Serialize(chunk, reg), new ChunkPos(2, -3), reg);

        Assert.False(result.Corrupt);
        Assert.NotNull(result.Chunk);
        var state = result.Chunk!.GetBehaviorState(5, 7, 5);
        Assert.NotNull(state);
        Assert.Equal(255, state!.Value.ReceivedSignal);
    }

    [Fact]
    public void RoundTrip_TicksInStateMax_ReadsBackSameTicks()
    {
        var reg = new BlockRegistry();
        var stone = reg.Register(new BlockDefinition("base:stone", true, default));
        var chunk = new Chunk(new ChunkPos(2, -3));
        chunk.Set(5, 7, 5, stone);
        // 保存形式は int（32 ビット符号付き）で書く。受け付ける最大値は int.MaxValue。
        chunk.SetBehaviorState(5, 7, 5, new BlockBehaviorState("idle", int.MaxValue, false, 0));

        var ser = new ChunkSerializer();
        var result = ser.Deserialize(ser.Serialize(chunk, reg), new ChunkPos(2, -3), reg);

        Assert.False(result.Corrupt);
        Assert.NotNull(result.Chunk);
        var state = result.Chunk!.GetBehaviorState(5, 7, 5);
        Assert.NotNull(state);
        Assert.Equal(int.MaxValue, state!.Value.TicksInState);
    }

    [Fact]
    public void RoundTrip_TicksInStateZero_ReadsBackSameTicks()
    {
        var reg = new BlockRegistry();
        var stone = reg.Register(new BlockDefinition("base:stone", true, default));
        var chunk = new Chunk(new ChunkPos(2, -3));
        chunk.Set(5, 7, 5, stone);
        chunk.SetBehaviorState(5, 7, 5, new BlockBehaviorState("idle", 0, false, 0));

        var ser = new ChunkSerializer();
        var result = ser.Deserialize(ser.Serialize(chunk, reg), new ChunkPos(2, -3), reg);

        Assert.False(result.Corrupt);
        Assert.NotNull(result.Chunk);
        var state = result.Chunk!.GetBehaviorState(5, 7, 5);
        Assert.NotNull(state);
        Assert.Equal(0, state!.Value.TicksInState);
    }
}
