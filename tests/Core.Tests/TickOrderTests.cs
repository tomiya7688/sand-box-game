using SandBox.Core;
using Xunit;

namespace Core.Tests;

public class TickOrderTests
{
    [Fact]
    public void WorldPosOrder_SortsByYThenZThenX()
    {
        var list = new List<WorldPos>
        {
            new(5, 1, 0), new(0, 0, 9), new(3, 0, 2), new(1, 0, 2), new(0, 1, 0),
        };
        list.Sort(WorldPosOrder.Instance);
        Assert.Equal(new[]
        {
            new WorldPos(1, 0, 2), new WorldPos(3, 0, 2), new WorldPos(0, 0, 9),
            new WorldPos(0, 1, 0), new WorldPos(5, 1, 0),
        }, list.ToArray());
    }

    [Fact]
    public void WorldPosOrder_NegativeCoordinates()
    {
        var o = WorldPosOrder.Instance;
        Assert.True(o.Compare(new WorldPos(-1, 0, 0), new WorldPos(0, 0, 0)) < 0);
        Assert.True(o.Compare(new WorldPos(0, 0, -1), new WorldPos(0, 0, 0)) < 0);
        Assert.Equal(0, o.Compare(new WorldPos(-3, 2, -4), new WorldPos(-3, 2, -4)));
    }
}
