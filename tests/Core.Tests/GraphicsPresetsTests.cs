using SandBox.Core;
using Xunit;

namespace Core.Tests;

public class GraphicsPresetsTests
{
    [Fact]
    public void All_HasThreeInOrder()
    {
        var ids = GraphicsPresets.All.Select(p => p.Id).ToArray();
        Assert.Equal(new[] { GraphicsPresetId.Low, GraphicsPresetId.Medium, GraphicsPresetId.High }, ids);
    }

    [Fact]
    public void Default_IsMedium()
    {
        Assert.Equal(GraphicsPresetId.Medium, GraphicsPresets.Default);
    }

    [Fact]
    public void Get_ReturnsTableValues()
    {
        Assert.Equal(
            new GraphicsPreset(GraphicsPresetId.Low, 4, false, 2048, 64, 0, false, 0.75f, 2, 2),
            GraphicsPresets.Get(GraphicsPresetId.Low));
        Assert.Equal(
            new GraphicsPreset(GraphicsPresetId.Medium, 8, false, 2048, 64, 2, false, 1.0f, 4, 4),
            GraphicsPresets.Get(GraphicsPresetId.Medium));
        Assert.Equal(
            new GraphicsPreset(GraphicsPresetId.High, 12, true, 2048, 64, 4, true, 1.0f, 6, 6),
            GraphicsPresets.Get(GraphicsPresetId.High));
    }

    [Fact]
    public void Next_Cycles()
    {
        Assert.Equal(GraphicsPresetId.Medium, GraphicsPresets.Next(GraphicsPresetId.Low));
        Assert.Equal(GraphicsPresetId.High, GraphicsPresets.Next(GraphicsPresetId.Medium));
        Assert.Equal(GraphicsPresetId.Low, GraphicsPresets.Next(GraphicsPresetId.High));
    }

    [Theory]
    [InlineData("low", GraphicsPresetId.Low)]
    [InlineData("MEDIUM", GraphicsPresetId.Medium)]
    [InlineData("High", GraphicsPresetId.High)]
    public void TryParse_IsCaseInsensitive(string text, GraphicsPresetId expected)
    {
        Assert.True(GraphicsPresets.TryParse(text, out var id));
        Assert.Equal(expected, id);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("Ultra")]
    [InlineData("1")]
    public void TryParse_RejectsUnknownNullEmpty(string? text)
    {
        Assert.False(GraphicsPresets.TryParse(text, out _));
    }

    [Fact]
    public void AllBuiltInPresets_PassValidate()
    {
        foreach (var p in GraphicsPresets.All)
            Assert.Empty(GraphicsPresets.Validate(p));
    }

    [Fact]
    public void Validate_NamesTheBadKey()
    {
        var bad = GraphicsPresets.Get(GraphicsPresetId.Medium) with { ViewDistanceChunks = 1, Msaa = 3 };

        var errors = GraphicsPresets.Validate(bad);

        Assert.Contains(errors, e => e.Contains("ViewDistanceChunks"));
        Assert.Contains(errors, e => e.Contains("Msaa"));
    }
}
