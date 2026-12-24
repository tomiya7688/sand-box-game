using SandBox.Core;
using Xunit;

namespace Core.Tests;

// バグ探し（範囲外の入力）。再現するまで落ちる。
public class ChunkSerializerBugHuntTests
{
    [Fact]
    public void FacingWithNegativeIndex_IsRejectedOnSave()
    {
        var reg = new BlockRegistry();
        var chunk = new Chunk(new ChunkPos(0, 0));
        chunk.Facings[-1] = Facing.East;

        Assert.Throws<ArgumentOutOfRangeException>(() => new ChunkSerializer().Serialize(chunk, reg));
    }

    [Fact]
    public void BehaviorStateWithNegativeIndex_RoundTripIsNotCorrupt()
    {
        // 決定: 負の添字は不正な値。保存のときに拒否する（読めない状態のファイルを作らない）。
        var reg = new BlockRegistry();
        var chunk = new Chunk(new ChunkPos(0, 0));
        chunk.BehaviorStates[-1] = new BlockBehaviorState("idle", 0, false, 0);

        var ser = new ChunkSerializer();
        Assert.Throws<ArgumentOutOfRangeException>(() => ser.Serialize(chunk, reg));
    }
}
