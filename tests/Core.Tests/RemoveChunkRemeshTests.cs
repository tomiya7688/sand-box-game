using SandBox.Core;
using Xunit;

namespace Core.Tests;

public class RemoveChunkRemeshTests
{
    private static World Setup()
    {
        var reg = new BlockRegistry();
        return new World(reg);
    }

    private static Chunk Add(World world, int cx, int cz)
    {
        var c = new Chunk(new ChunkPos(cx, cz));
        world.AddChunk(c);
        return c;
    }

    [Fact]
    public void RemoveChunk_MarksLoadedEdgeNeighbourMeshDirty()
    {
        var world = Setup();
        Add(world, 0, 0);
        var neighbour = Add(world, 1, 0);
        neighbour.MeshDirty = false;

        Assert.True(world.RemoveChunk(new ChunkPos(0, 0)));

        Assert.True(neighbour.MeshDirty);
    }

    [Fact]
    public void RemoveChunk_NotLoaded_ReturnsFalseAndDoesNotThrow()
    {
        var world = Setup();
        var neighbour = Add(world, 1, 0);
        neighbour.MeshDirty = false;

        var removed = world.RemoveChunk(new ChunkPos(5, 5));

        Assert.False(removed);
        Assert.False(neighbour.MeshDirty);
    }
}
