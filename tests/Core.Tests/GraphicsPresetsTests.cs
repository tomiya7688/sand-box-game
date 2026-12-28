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
            new GraphicsPreset(GraphicsPresetId.Low, 4, false, 2048, 64, 0, false, 0.75f, 2, 2, false),
            GraphicsPresets.Get(GraphicsPresetId.Low));
        Assert.Equal(
            new GraphicsPreset(GraphicsPresetId.Medium, 8, false, 2048, 64, 2, false, 1.0f, 4, 4, false),
            GraphicsPresets.Get(GraphicsPresetId.Medium));
        Assert.Equal(
            new GraphicsPreset(GraphicsPresetId.High, 12, false, 2048, 64, 4, true, 1.0f, 6, 6, false),
            GraphicsPresets.Get(GraphicsPresetId.High));
    }

    // Glow は全プリセットで切っている。Glow ありの画像では草と地平線が白く飛んだため（台帳 stage 5 の Ruling を参照）。
    [Fact]
    public void Glow_OffForAllPresets()
    {
        var glow = GraphicsPresets.All.ToDictionary(p => p.Id, p => p.GlowEnabled);

        Assert.False(glow[GraphicsPresetId.Low]);
        Assert.False(glow[GraphicsPresetId.Medium]);
        Assert.False(glow[GraphicsPresetId.High]);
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

    private static GraphicsPreset Medium() => GraphicsPresets.Get(GraphicsPresetId.Medium);

    private static void AssertOnly(GraphicsPreset p, string key, bool valid)
    {
        var errors = GraphicsPresets.Validate(p);
        if (valid)
            Assert.Empty(errors);
        else
            Assert.Contains(errors, e => e.Contains(key));
    }

    [Theory]
    [InlineData(1, false)]
    [InlineData(2, true)]
    [InlineData(16, true)]
    [InlineData(17, false)]
    public void Validate_ViewDistanceChunks_Boundaries(int value, bool valid)
        => AssertOnly(Medium() with { ViewDistanceChunks = value }, "ViewDistanceChunks", valid);

    [Theory]
    [InlineData(0, true)]
    [InlineData(1, false)]
    [InlineData(2, true)]
    [InlineData(3, false)]
    [InlineData(4, true)]
    public void Validate_Msaa_Boundaries(int value, bool valid)
        => AssertOnly(Medium() with { Msaa = value }, "Msaa", valid);

    [Theory]
    [InlineData(0.49f, false)]
    [InlineData(0.5f, true)]
    [InlineData(1.0f, true)]
    [InlineData(1.01f, false)]
    [InlineData(float.NaN, false)]
    public void Validate_RenderScale_Boundaries(float value, bool valid)
        => AssertOnly(Medium() with { RenderScale = value }, "RenderScale", valid);

    [Theory]
    [InlineData(0, false)]
    [InlineData(1, true)]
    [InlineData(16, true)]
    [InlineData(17, false)]
    public void Validate_MaxRebuildPerFrame_Boundaries(int value, bool valid)
        => AssertOnly(Medium() with { MaxRebuildPerFrame = value }, "MaxRebuildPerFrame", valid);

    [Theory]
    [InlineData(0, false)]
    [InlineData(1, true)]
    [InlineData(16, true)]
    [InlineData(17, false)]
    public void Validate_MaxGeneratePerFrame_Boundaries(int value, bool valid)
        => AssertOnly(Medium() with { MaxGeneratePerFrame = value }, "MaxGeneratePerFrame", valid);

    [Theory]
    [InlineData(1000, false)]
    [InlineData(2048, true)]
    public void Validate_ShadowAtlasSize_Boundaries(int value, bool valid)
        => AssertOnly(Medium() with { ShadowAtlasSize = value }, "ShadowAtlasSize", valid);

    [Theory]
    [InlineData(-1f, false)]
    [InlineData(0f, false)]
    [InlineData(0.01f, true)]
    [InlineData(64f, true)]
    [InlineData(float.NaN, false)]
    [InlineData(float.PositiveInfinity, false)]
    public void Validate_ShadowMaxDistance_Boundaries(float value, bool valid)
        => AssertOnly(Medium() with { ShadowMaxDistance = value }, "ShadowMaxDistance", valid);
}
