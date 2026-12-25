using SandBox.Core;
using Xunit;

namespace Core.Tests;

// Issue #445: 動きの状態の名前が長さ 0 なら、破損として拒否する。
public class ChunkSerializerEmptyStateNameTests
{
    [Fact]
    public void ZeroLengthStateName_IsCorruptOnLoad()
    {
        var reg = new BlockRegistry();
        var chunk = new Chunk(new ChunkPos(0, 0));
        chunk.BehaviorStates[0] = new BlockBehaviorState("", 0, false, 0);

        var ser = new ChunkSerializer();
        var result = ser.Deserialize(ser.Serialize(chunk, reg), new ChunkPos(0, 0), reg);

        Assert.True(result.Corrupt);
    }
}
