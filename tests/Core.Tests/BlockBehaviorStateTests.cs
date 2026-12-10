using SandBox.Core;
using Xunit;

namespace Core.Tests;

public class BlockBehaviorStateTests
{
    [Fact]
    public void SetAndGetBehaviorState_RoundTrips()
    {
        var chunk = new Chunk(new ChunkPos(0, 0));
        chunk.SetBehaviorState(3, 20, 7, new BlockBehaviorState("open", 5, false, 0));
        var s = chunk.GetBehaviorState(3, 20, 7);
        Assert.NotNull(s);
        Assert.Equal("open", s!.Value.CurrentState);
        Assert.Equal(5, s.Value.TicksInState);
    }

    [Fact]
    public void NoStateStored_ReturnsNull()
    {
        var chunk = new Chunk(new ChunkPos(0, 0));
        Assert.Null(chunk.GetBehaviorState(0, 0, 0));
    }

    [Fact]
    public void SetBehaviorState_DoesNotChangeBlockId()
    {
        var chunk = new Chunk(new ChunkPos(0, 0));
        chunk.Set(1, 2, 3, 9);
        chunk.SetBehaviorState(1, 2, 3, new BlockBehaviorState("a", 0, true, 4));
        Assert.Equal(9, chunk.Get(1, 2, 3));
        Assert.Equal(1, chunk.BehaviorStates.Count);
    }
}
