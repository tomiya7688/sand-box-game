using SandBox.Core;

namespace Core.Tests;

public class DirectionMathTests
{
    [Theory]
    [InlineData(NeighborDir.North, Direction.North)]
    [InlineData(NeighborDir.East, Direction.East)]
    [InlineData(NeighborDir.South, Direction.South)]
    [InlineData(NeighborDir.West, Direction.West)]
    [InlineData(NeighborDir.Up, Direction.Up)]
    [InlineData(NeighborDir.Down, Direction.Down)]
    public void Resolve_AbsoluteDirections_IgnoreFacing(NeighborDir dir, Direction expected)
    {
        foreach (var f in new[] { Facing.North, Facing.East, Facing.South, Facing.West })
            Assert.Equal(expected, DirectionMath.Resolve(dir, f));
    }

    [Theory]
    [InlineData(Facing.North, Direction.North, Direction.South, Direction.West, Direction.East)]
    [InlineData(Facing.East, Direction.East, Direction.West, Direction.North, Direction.South)]
    [InlineData(Facing.South, Direction.South, Direction.North, Direction.East, Direction.West)]
    [InlineData(Facing.West, Direction.West, Direction.East, Direction.South, Direction.North)]
    public void Resolve_RelativeDirections_RotateWithFacing(Facing f, Direction front, Direction back, Direction left, Direction right)
    {
        Assert.Equal(front, DirectionMath.Resolve(NeighborDir.Front, f));
        Assert.Equal(back, DirectionMath.Resolve(NeighborDir.Back, f));
        Assert.Equal(left, DirectionMath.Resolve(NeighborDir.Left, f));
        Assert.Equal(right, DirectionMath.Resolve(NeighborDir.Right, f));
    }

    [Theory]
    [InlineData(Direction.North, 5, 5, 4)]
    [InlineData(Direction.South, 5, 5, 6)]
    [InlineData(Direction.East, 6, 5, 5)]
    [InlineData(Direction.West, 4, 5, 5)]
    [InlineData(Direction.Up, 5, 6, 5)]
    [InlineData(Direction.Down, 5, 4, 5)]
    public void Offset_MovesOneBlock(Direction d, int x, int y, int z)
    {
        Assert.Equal(new WorldPos(x, y, z), DirectionMath.Offset(new WorldPos(5, 5, 5), d));
    }

    [Fact]
    public void Offset_East_FromIntMaxValue_DoesNotWrapToIntMinValue()
    {
        // int.MaxValue から +1 したとき、折り返して int.MinValue（別の場所）を返さないこと。
        // 例外で拒否すること。
        var start = new WorldPos(int.MaxValue, 0, 0);

        Assert.Throws<OverflowException>(() => DirectionMath.Offset(start, Direction.East));
    }

    // #154: 範囲外の方向は黙って左にせず、例外にする
    [Fact]
    public void Resolve_out_of_range_direction_throws()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => DirectionMath.Resolve((NeighborDir)42, Facing.North));
    }

    [Fact]
    public void Resolve_left_is_still_left_for_every_facing()
    {
        Assert.Equal((Direction)3, DirectionMath.Resolve(NeighborDir.Left, Facing.North));
        Assert.Equal((Direction)0, DirectionMath.Resolve(NeighborDir.Left, Facing.East));
    }
}
