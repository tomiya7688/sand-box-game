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

    // 決定: 動きの状態の添字は 0 以上 BlockCount 未満。範囲外は保存のときに拒否する（読めない状態のファイルを作らない）。
    [Theory]
    [InlineData(-1)]
    [InlineData(Chunk.SizeXZ * Chunk.Height * Chunk.SizeXZ)]
    public void BehaviorStateIndexOutOfRange_IsRejectedOnSave(int index)
    {
        var reg = new BlockRegistry();
        var chunk = new Chunk(new ChunkPos(0, 0));
        chunk.BehaviorStates[index] = new BlockBehaviorState("idle", 0, false, 0);

        var ser = new ChunkSerializer();
        Assert.Throws<ArgumentOutOfRangeException>(() => ser.Serialize(chunk, reg));
    }

    // 決定: 未登録の ID は保存のときに拒否する（air として黙って書くと、データが黙って消えるため）。
    [Fact]
    public void Serialize_UnregisteredId_IsNotSilentlyErasedToAir()
    {
        var reg = new BlockRegistry(); // 登録は base:air（ID 0）だけ
        var chunk = new Chunk(new ChunkPos(0, 0));
        chunk.Set(0, 0, 0, 999);

        Assert.Throws<ArgumentOutOfRangeException>(() => new ChunkSerializer().Serialize(chunk, reg));
    }
}
