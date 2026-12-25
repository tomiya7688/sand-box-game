using SandBox.Core;
using Xunit;

namespace Core.Tests;

public class WorldAddChunkDuplicateTests
{
    [Fact]
    public void AddChunk_SamePositionTwice_ThrowsInvalidOperationException_AndKeepsFirstChunk()
    {
        var reg = new BlockRegistry();
        var world = new World(reg);
        var first = new Chunk(new ChunkPos(2, -3));
        var second = new Chunk(new ChunkPos(2, -3));
        world.AddChunk(first);

        var ex = Assert.Throws<InvalidOperationException>(() => world.AddChunk(second));
        Assert.Contains("(2, -3)", ex.Message);
        Assert.Same(first, world.GetChunk(new ChunkPos(2, -3)));
    }
}
