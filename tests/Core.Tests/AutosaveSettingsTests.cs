using SandBox.Core;
using Xunit;

namespace Core.Tests;

public class AutosaveSettingsTests
{
    [Fact]
    public void Default_IsThirtySeconds()
    {
        Assert.Equal(30.0, AutosaveSettings.DefaultIntervalSeconds);
    }

    [Fact]
    public void ValidInterval_IsKept()
    {
        Assert.Equal(10.0, AutosaveSettings.NormalizeIntervalSeconds(10.0));
        Assert.Equal(120.5, AutosaveSettings.NormalizeIntervalSeconds(120.5));
    }

    [Theory]
    [InlineData(0.0)]
    [InlineData(-1.0)]
    [InlineData(double.NaN)]
    [InlineData(double.PositiveInfinity)]
    [InlineData(double.NegativeInfinity)]
    public void OutOfRangeInterval_FallsBackToDefault(double value)
    {
        Assert.Equal(AutosaveSettings.DefaultIntervalSeconds, AutosaveSettings.NormalizeIntervalSeconds(value));
    }
}
