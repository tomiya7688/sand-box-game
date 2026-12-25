using SandBox.Core;
using Xunit;

namespace Core.Tests;

public class VoxelRaycastTests
{
    private static (World world, ushort stone) Make(params (int x, int y, int z)[] blocks)
    {
        var reg = new BlockRegistry();
        var stone = reg.Register(new BlockDefinition("base:stone", true, default));
        var world = new World(reg);
        var chunk = new Chunk(new ChunkPos(0, 0));
        foreach (var (x, y, z) in blocks) chunk.Set(x, y, z, stone);
        world.AddChunk(chunk);
        return (world, stone);
    }

    [Fact]
    public void Cast_HitsFirstSolidBlockAlongRay()
    {
        var (world, _) = Make((5, 5, 5));
        var hit = VoxelRaycast.Cast(world, new Vec3(0.5f, 5.5f, 5.5f), new Vec3(1, 0, 0), 20, id => id != 0);
        Assert.NotNull(hit);
        Assert.Equal(new WorldPos(5, 5, 5), hit!.Value.Block);
        Assert.Equal(new WorldPos(4, 5, 5), hit.Value.Adjacent);
    }

    [Fact]
    public void Cast_ReturnsNull_WhenBeyondMaxDistance()
    {
        var (world, _) = Make((15, 5, 5));
        var hit = VoxelRaycast.Cast(world, new Vec3(0.5f, 5.5f, 5.5f), new Vec3(1, 0, 0), 3, id => id != 0);
        Assert.Null(hit);
    }

    [Fact]
    public void Cast_FromInsideSolidBlock_ReportsThatBlock()
    {
        var (world, _) = Make((5, 5, 5));
        var hit = VoxelRaycast.Cast(world, new Vec3(5.5f, 5.5f, 5.5f), new Vec3(1, 0, 0), 20, id => id != 0);
        Assert.NotNull(hit);
        Assert.Equal(new WorldPos(5, 5, 5), hit!.Value.Block);
        Assert.Equal(hit.Value.Block, hit.Value.Adjacent);
    }

    [Fact]
    public void Cast_NegativeDirection_HitsBlockAndReportsAdjacent()
    {
        var (world, _) = Make((2, 5, 5), (5, 9, 5), (5, 5, 1));
        var origin = new Vec3(8.5f, 5.5f, 5.5f);
        var hit = VoxelRaycast.Cast(world, origin, new Vec3(-1, 0, 0), 20, id => id != 0);
        Assert.Equal(new WorldPos(2, 5, 5), hit!.Value.Block);
        Assert.Equal(new WorldPos(3, 5, 5), hit.Value.Adjacent);

        hit = VoxelRaycast.Cast(world, new Vec3(5.5f, 12.5f, 5.5f), new Vec3(0, -1, 0), 20, id => id != 0);
        Assert.Equal(new WorldPos(5, 9, 5), hit!.Value.Block);
        Assert.Equal(new WorldPos(5, 10, 5), hit.Value.Adjacent);

        hit = VoxelRaycast.Cast(world, new Vec3(5.5f, 5.5f, 8.5f), new Vec3(0, 0, -1), 20, id => id != 0);
        Assert.Equal(new WorldPos(5, 5, 1), hit!.Value.Block);
        Assert.Equal(new WorldPos(5, 5, 2), hit.Value.Adjacent);
    }

    [Fact]
    public void Cast_Diagonal_StepsAcrossAxes()
    {
        var (world, _) = Make((3, 3, 3));
        var hit = VoxelRaycast.Cast(world, new Vec3(0.5f, 0.5f, 0.5f), new Vec3(1, 1, 1), 20, id => id != 0);
        Assert.Equal(new WorldPos(3, 3, 3), hit!.Value.Block);
    }

    [Fact]
    public void Cast_ZeroDirection_ReturnsNull()
    {
        var (world, _) = Make((5, 5, 5));
        Assert.Null(VoxelRaycast.Cast(world, new Vec3(0.5f, 5.5f, 5.5f), new Vec3(0, 0, 0), 20, id => id != 0));
    }

    // 何も固体がない世界で無限の距離を渡すと、DDA が止まらない（#152 系の回帰）。
    // ハングしたら失敗になるよう、別スレッドで実行して期限内に終わるかを見る。
    private static RayHit? CastWithin(World world, Vec3 origin, Vec3 direction, float maxDistance, int timeoutMs = 5000)
    {
        RayHit? result = null;
        var task = System.Threading.Tasks.Task.Run(() =>
            result = VoxelRaycast.Cast(world, origin, direction, maxDistance, id => id != 0));
        Assert.True(task.Wait(timeoutMs), "レイキャストが期限内に終わらなかった（無限ループの疑い）");
        return result;
    }

    [Fact]
    public void Cast_ReturnsNull_WhenMaxDistanceIsInfinite_AndNothingIsSolid()
    {
        var (world, _) = Make();
        Assert.Null(CastWithin(world, new Vec3(0.5f, 5.5f, 5.5f), new Vec3(1, 0, 0), float.PositiveInfinity));
    }

    [Fact]
    public void Cast_ReturnsNull_WhenOriginIsNaN_AndNothingIsSolid()
    {
        var (world, _) = Make();
        Assert.Null(CastWithin(world, new Vec3(float.NaN, 5.5f, 5.5f), new Vec3(1, 0, 0), 20));
    }
}
