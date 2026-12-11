using SandBox.Core;
using Xunit;

namespace Core.Tests;

public class ConnectionRemeshTests
{
    private static readonly Box C = new(new Vec3(0.375f, 0, 0.375f), new Vec3(0.625f, 1, 0.625f));
    private static readonly Box W = new(new Vec3(0, 0, 0.4375f), new Vec3(0.375f, 1, 0.5625f));

    private static BlockShape FenceShape() => new("fence", false, C, new[]
    {
        new ShapeArm(new ArmCondition("fence", Direction.West, null), W),
    });

    private static (BlockRegistry reg, World world, ushort fence) Setup()
    {
        var reg = new BlockRegistry();
        var fence = reg.Register(new BlockDefinition("t:fence", false, default, null, FenceShape()));
        return (reg, new World(reg), fence);
    }

    [Fact]
    public void SetBlock_FenceAtBorder_RemeshesNeighbourChunk()
    {
        var (reg, world, fence) = Setup();
        world.AddChunk(new Chunk(new ChunkPos(0, 0)));
        var east = new Chunk(new ChunkPos(1, 0));
        world.AddChunk(east);
        world.SetBlock(new WorldPos(16, 5, 5), fence);
        world.GetChunk(new ChunkPos(0, 0))!.MeshDirty = false;
        east.MeshDirty = false;
        east.SaveDirty = false;
        var serializer = new ChunkSerializer();
        var before = serializer.Serialize(east, reg);

        world.SetBlock(new WorldPos(15, 5, 5), fence);

        Assert.True(east.MeshDirty);
        Assert.Equal(new[] { C, W }, ShapeResolver.Resolve(world, new WorldPos(16, 5, 5), reg));
        Assert.False(east.SaveDirty);
        Assert.Equal(before, serializer.Serialize(east, reg));
    }

    [Fact]
    public void AddChunk_MarksLoadedNeighboursMeshDirty()
    {
        var (_, world, _) = Setup();
        var origin = new Chunk(new ChunkPos(0, 0));
        var far = new Chunk(new ChunkPos(5, 5));
        world.AddChunk(origin);
        world.AddChunk(far);
        origin.MeshDirty = false;
        far.MeshDirty = false;

        world.AddChunk(new Chunk(new ChunkPos(1, 0)));

        Assert.True(origin.MeshDirty);
        Assert.False(far.MeshDirty);
    }
}
