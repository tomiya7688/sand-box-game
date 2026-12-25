using SandBox.Core;

namespace Core.Tests;

public class ChunkPosTests
{
    [Fact]
    public void ToWorldOrigin_OnePastLargestChunkX_DoesNotWrapToNegative()
    {
        // int.MaxValue >> 4 のチャンクの次は、原点の X が int の上限を越える。
        // 折り返して負の値（別の場所）を返さず、拒否（例外）するか、正の明確な値であること。
        var pos = new ChunkPos((int.MaxValue >> 4) + 1, 0);

        var ex = Record.Exception(() =>
        {
            var origin = pos.ToWorldOrigin();
            Assert.True(origin.X > 0, $"折り返して X={origin.X} を返した");
        });

        if (ex is not null)
            Assert.IsType<OverflowException>(ex);
    }
}
