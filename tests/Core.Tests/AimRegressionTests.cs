using SandBox.Core;
using Xunit;

namespace Core.Tests;

public class AimRegressionTests
{
    [Fact]
    public void Cast_NaNDirection_ReturnsNull_WithoutThrowing()
    {
        var reg = new BlockRegistry();
        var stone = reg.Register(new BlockDefinition("base:stone", true, default));
        var world = new World(reg);
        var chunk = new Chunk(new ChunkPos(0, 0));
        chunk.Set(5, 5, 5, stone);
        world.AddChunk(chunk);

        // #152: NaN の方向は len < 1e-6f を通り抜け、Math.Sign(NaN) で ArithmeticException になる。
        var hit = VoxelRaycast.Cast(world, new Vec3(0.5f, 5.5f, 5.5f), new Vec3(float.NaN, 0, 0), 20, id => id != 0);
        Assert.Null(hit);
    }

    [Fact]
    public void Cast_ZeroDirection_ReturnsNull_WithoutThrowing()
    {
        var reg = new BlockRegistry();
        var stone = reg.Register(new BlockDefinition("base:stone", true, default));
        var world = new World(reg);
        var chunk = new Chunk(new ChunkPos(0, 0));
        chunk.Set(5, 5, 5, stone);
        world.AddChunk(chunk);

        var hit = VoxelRaycast.Cast(world, new Vec3(0.5f, 5.5f, 5.5f), new Vec3(0, 0, 0), 20, id => id != 0);
        Assert.Null(hit);
    }

    [Fact]
    public void Cast_InfiniteDirection_ReturnsNull_WithoutThrowing()
    {
        var reg = new BlockRegistry();
        var stone = reg.Register(new BlockDefinition("base:stone", true, default));
        var world = new World(reg);
        var chunk = new Chunk(new ChunkPos(0, 0));
        chunk.Set(5, 5, 5, stone);
        world.AddChunk(chunk);

        // #152: 無限大の方向は正規化で NaN になり、Math.Sign(NaN) で ArithmeticException になる。
        var hit = VoxelRaycast.Cast(world, new Vec3(0.5f, 5.5f, 5.5f), new Vec3(float.PositiveInfinity, 0, 0), 20, id => id != 0);
        Assert.Null(hit);
    }
}
