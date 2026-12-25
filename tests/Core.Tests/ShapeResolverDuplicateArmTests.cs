using SandBox.Core;
using Xunit;

namespace Core.Tests;

// Issue #72 項目 1: 同じ箱が腕に重複していても、Resolve は同じ箱を 1 つだけ返す。
public class ShapeResolverDuplicateArmTests
{
    private static readonly Box C = new(new Vec3(0.375f, 0, 0.375f), new Vec3(0.625f, 1, 0.625f));
    private static readonly Box N = new(new Vec3(0.4375f, 0, 0), new Vec3(0.5625f, 1, 0.375f));

    private static (BlockRegistry reg, World world, ushort id) Setup(BlockShape shape)
    {
        var reg = new BlockRegistry();
        var id = reg.Register(new BlockDefinition("t:fence", false, default, null, shape));
        var world = new World(reg);
        var chunk = new Chunk(new ChunkPos(0, 0));
        world.AddChunk(chunk);
        chunk.Set(5, 5, 5, id);
        return (reg, world, id);
    }

    [Fact]
    public void DuplicateUnconditionalArm_IsReturnedOnce()
    {
        var shape = new BlockShape("fence", false, C, new[]
        {
            new ShapeArm(null, N),
            new ShapeArm(null, N),
        });
        var (reg, world, _) = Setup(shape);
        Assert.Equal(new[] { C, N }, ShapeResolver.Resolve(world, new WorldPos(5, 5, 5), reg));
    }

    [Fact]
    public void ArmEqualToCenter_IsNotReturnedTwice()
    {
        var shape = new BlockShape("fence", false, C, new[]
        {
            new ShapeArm(null, C),
        });
        var (reg, world, _) = Setup(shape);
        Assert.Equal(new[] { C }, ShapeResolver.Resolve(world, new WorldPos(5, 5, 5), reg));
    }
}
