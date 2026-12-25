using SandBox.Core;

namespace Core.Tests;

public class ChunkPosTests
{
    [Fact]
    public void ToWorldOrigin_OnePastLargestChunkX_DoesNotWrapToNegative()
    {
        // int.MaxValue >> 4 のチャンクの次は、原点の X が int の上限を越える。
        // 折り返して負の値（別の場所）を返さず、拒否（例外）すること。
        var pos = new ChunkPos((int.MaxValue >> 4) + 1, 0);

        Assert.Throws<OverflowException>(() => pos.ToWorldOrigin());
    }
}
