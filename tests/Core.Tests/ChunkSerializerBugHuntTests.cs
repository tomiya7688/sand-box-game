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
}
