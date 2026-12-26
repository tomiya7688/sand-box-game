using SandBox.Core;
using Xunit;

namespace Core.Tests;

public class FiniteCoordinateTests
{
    [Fact]
    public void Keep_NaN_ReturnsLastFinite()
    {
        Assert.Equal(12.5, FiniteCoordinate.Keep(double.NaN, 12.5));
    }

    [Fact]
    public void Keep_PositiveInfinity_ReturnsLastFinite()
    {
        Assert.Equal(-3.25, FiniteCoordinate.Keep(double.PositiveInfinity, -3.25));
    }

    [Fact]
    public void Keep_NegativeInfinity_ReturnsLastFinite()
    {
        Assert.Equal(7.0, FiniteCoordinate.Keep(double.NegativeInfinity, 7.0));
    }

    [Fact]
    public void Keep_NormalValue_ReturnsValueAsIs()
    {
        Assert.Equal(4.75, FiniteCoordinate.Keep(4.75, 1.0));
    }
}
