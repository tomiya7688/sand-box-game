using SandBox.Core;

namespace Core.Tests;

public class CoordinateTests
{
    // 負の座標でも切り捨てではなく床除算になること
    [Theory]
    [InlineData(0, 0, 0)]
    [InlineData(15, 0, 0)]
    [InlineData(16, 1, 1)]
    [InlineData(-1, -1, -1)]
    [InlineData(-16, -1, -1)]
    [InlineData(-17, -2, -2)]
    public void FromWorld_UsesFloorDivision(int x, int z, int expectedChunk)
    {
        var chunk = ChunkPos.FromWorld(new WorldPos(x, 0, z));
        Assert.Equal(expectedChunk, chunk.CX);
    }

    [Fact]
    public void LocalCoordinates_AreAlwaysWithinChunk()
    {
        var pos = new WorldPos(-1, 5, -1);
        Assert.Equal(15, pos.LocalX);
        Assert.Equal(15, pos.LocalZ);
    }
}
