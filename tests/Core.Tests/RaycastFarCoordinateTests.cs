using SandBox.Core;
using Xunit;

namespace Core.Tests;

public class RaycastFarCoordinateTests
{
    // 16777216 = 2^24 付近では float の精度が 1 になり、小数部（.9）が失われる。
    // 始点 16777215.9 の真のセルは 16777215。float の始点は 16777216 に丸まる。
    [Fact]
    public void RaycastFar_StartNearTwoPow24_HitsTrueCell()
    {
        var reg = new BlockRegistry();
        var stone = reg.Register(new BlockDefinition("base:stone", true, default));
        var world = new World(reg);
        // ワールド x = 16777215 は、チャンク CX = 1048575 のローカル x = 15。
        var chunk = new Chunk(new ChunkPos(1048575, 0));
        chunk.Set(15, 5, 5, stone);
        world.AddChunk(chunk);

        var hit = VoxelRaycast.Cast(world, 16777215.9, 5.5, 5.5, new Vec3(1, 0, 0), 20, id => id != 0);

        Assert.NotNull(hit);
        Assert.Equal(new WorldPos(16777215, 5, 5), hit!.Value.Block);
    }
}
