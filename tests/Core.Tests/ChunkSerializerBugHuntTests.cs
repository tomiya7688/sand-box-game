using SandBox.Core;
using Xunit;

namespace Core.Tests;

// バグ探し（範囲外の入力）。再現するまで落ちる。
public class ChunkSerializerBugHuntTests
{
    [Fact]
    public void BehaviorStateWithNegativeIndex_RoundTripIsNotCorrupt()
    {
        var reg = new BlockRegistry();
        var chunk = new Chunk(new ChunkPos(0, 0));
        chunk.BehaviorStates[-1] = new BlockBehaviorState("idle", 0, false, 0);

        var ser = new ChunkSerializer();
        var result = ser.Deserialize(ser.Serialize(chunk, reg), new ChunkPos(0, 0), reg);
        Assert.False(result.Corrupt);
    }
}
