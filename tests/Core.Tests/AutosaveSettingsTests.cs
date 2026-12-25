using SandBox.Core;
using Xunit;

namespace Core.Tests;

public class AutosaveSettingsTests : IDisposable
{
    private readonly string _dir = Path.Combine(Path.GetTempPath(), "autosettings_" + Guid.NewGuid().ToString("N"));

    public void Dispose()
    {
        if (Directory.Exists(_dir)) Directory.Delete(_dir, true);
    }

    private string Write(string json)
    {
        Directory.CreateDirectory(_dir);
        var path = Path.Combine(_dir, "autosave.json");
        File.WriteAllText(path, json);
        return path;
    }

    [Fact]
    public void LoadInterval_ReadsTheSavedSetting()
    {
        Assert.Equal(10.0, AutosaveSettings.LoadIntervalSeconds(Write("{ \"saveIntervalSeconds\": 10 }")));
    }

    [Fact]
    public void LoadInterval_MissingFile_IsDefault()
    {
        Assert.Equal(AutosaveSettings.DefaultIntervalSeconds,
            AutosaveSettings.LoadIntervalSeconds(Path.Combine(_dir, "nope.json")));
    }

    [Theory]
    [InlineData("{ \"saveIntervalSeconds\": 0 }")]
    [InlineData("{ \"saveIntervalSeconds\": -5 }")]
    [InlineData("{ \"saveIntervalSeconds\": \"abc\" }")]
    [InlineData("{ \"other\": 5 }")]
    [InlineData("{ broken json")]
    [InlineData("[1, 2]")]
    public void LoadInterval_BadContent_IsDefault(string json)
    {
        Assert.Equal(AutosaveSettings.DefaultIntervalSeconds, AutosaveSettings.LoadIntervalSeconds(Write(json)));
    }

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

    [Theory]
    [InlineData(1e-9)]
    [InlineData(0.5)]
    public void TinyPositiveInterval_IsClampedToOneSecond(double value)
    {
        Assert.Equal(1.0, AutosaveSettings.NormalizeIntervalSeconds(value));
    }
}
