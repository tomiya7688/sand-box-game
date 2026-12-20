using SandBox.Core;
using Xunit;

namespace Core.Tests;

public class MotionSlideReleaseTests
{
    private static World TwoChunks(out Chunk a, out Chunk b)
    {
        var world = new World(new BlockRegistry());
        a = new Chunk(new ChunkPos(0, 0));
        b = new Chunk(new ChunkPos(1, 0));
        world.AddChunk(a);
        world.AddChunk(b);
        return world;
    }

    private static MotionRecord Rec() => new(new WorldPos(15, 5, 0), new WorldPos(16, 5, 0), 1, 0, 4);

    [Fact]
    public void CannotRelease_WhileFromOrToChunkStillDirty()
    {
        var world = TwoChunks(out var a, out var b);
        a.MeshDirty = false; b.MeshDirty = true;
        Assert.False(Rec().CanReleaseSlideNode(world));
        a.MeshDirty = true; b.MeshDirty = false;
        Assert.False(Rec().CanReleaseSlideNode(world));
    }

    [Fact]
    public void CanRelease_OnceBothChunksRebuilt_OrNotLoaded()
    {
        var world = TwoChunks(out var a, out var b);
        a.MeshDirty = false; b.MeshDirty = false;
        Assert.True(Rec().CanReleaseSlideNode(world));
        Assert.True(Rec().CanReleaseSlideNode(new World(new BlockRegistry())));
    }
}
