using SandBox.Core;
using Xunit;

namespace Core.Tests;

public class FacingMathTests
{
    [Theory]
    [InlineData(0f, -1f, Facing.North)]
    [InlineData(1f, 0f, Facing.East)]
    [InlineData(0f, 1f, Facing.South)]
    [InlineData(-1f, 0f, Facing.West)]
    [InlineData(0.8f, -0.6f, Facing.East)]
    [InlineData(0.6f, -0.8f, Facing.North)]
    [InlineData(0.7f, 0.7f, Facing.South)]
    [InlineData(0f, 0f, Facing.North)]
    public void FromLook_PicksHorizontalFacing(float dx, float dz, Facing expected)
        => Assert.Equal(expected, FacingMath.FromLook(dx, dz));

    [Theory]
    [InlineData(Facing.North, 0f)]
    [InlineData(Facing.East, -90f)]
    [InlineData(Facing.South, -180f)]
    [InlineData(Facing.West, -270f)]
    public void YawDegrees_IsMinusNinetyPerTurn(Facing facing, float expected)
        => Assert.Equal(expected, FacingMath.YawDegrees(facing));

    [Theory]
    [InlineData(Facing.North, "北")]
    [InlineData(Facing.East, "東")]
    [InlineData(Facing.South, "南")]
    [InlineData(Facing.West, "西")]
    public void Name_IsJapaneseCompassPoint(Facing facing, string expected)
        => Assert.Equal(expected, FacingMath.Name(facing));

    [Fact]
    public void PlacementText_ShowsFacingOnlyWhenBlockHasFacing()
    {
        Assert.Equal("置く向き: 東", FacingMath.PlacementText(true, 1f, 0f));
        Assert.Equal("置く向き: 北", FacingMath.PlacementText(true, 0f, -1f));
        Assert.Null(FacingMath.PlacementText(false, 1f, 0f));
    }

    // #154: NaN の視線を黙って北にせず、例外にする（表示は出さない）
    [Fact]
    public void FromLook_NaN_throws_instead_of_silently_facing_north()
    {
        Assert.Throws<ArgumentException>(() => FacingMath.FromLook(float.NaN, 1f));
        Assert.Throws<ArgumentException>(() => FacingMath.FromLook(1f, float.NaN));
    }

    [Fact]
    public void FromLook_infinity_throws()
    {
        Assert.Throws<ArgumentException>(() => FacingMath.FromLook(float.PositiveInfinity, 0f));
    }

    [Fact]
    public void PlacementText_with_non_finite_look_shows_nothing()
    {
        Assert.Null(FacingMath.PlacementText(true, float.NaN, 1f));
    }

    [Fact]
    public void PlacementText_with_finite_look_still_shows_the_direction()
    {
        Assert.Equal("置く向き: 東", FacingMath.PlacementText(true, 1f, 0f));
    }
}
