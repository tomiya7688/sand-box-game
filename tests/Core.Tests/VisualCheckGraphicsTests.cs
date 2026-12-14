using SandBox.Core;
using Xunit;

namespace Core.Tests;

public class VisualCheckGraphicsTests
{
    [Fact]
    public void Resolve_Null_IsMediumWithoutWarning()
    {
        var id = VisualCheckGraphics.Resolve(null, out var warning);
        Assert.Equal(GraphicsPresetId.Medium, id);
        Assert.Null(warning);
    }

    [Fact]
    public void Resolve_EmptyOrWhitespace_IsMediumWithoutWarning()
    {
        foreach (var value in new[] { "", "  " })
        {
            var id = VisualCheckGraphics.Resolve(value, out var warning);
            Assert.Equal(GraphicsPresetId.Medium, id);
            Assert.Null(warning);
        }
    }

    [Fact]
    public void Resolve_KnownName_IsThatPresetWithoutWarning()
    {
        Assert.Equal(GraphicsPresetId.High, VisualCheckGraphics.Resolve("high", out var w1));
        Assert.Equal(GraphicsPresetId.High, VisualCheckGraphics.Resolve("HIGH", out var w2));
        Assert.Equal(GraphicsPresetId.Low, VisualCheckGraphics.Resolve("Low", out var w3));
        Assert.Null(w1);
        Assert.Null(w2);
        Assert.Null(w3);
    }

    [Fact]
    public void Resolve_UnknownName_IsMediumWithWarning()
    {
        var id = VisualCheckGraphics.Resolve("ultra", out var warning);
        Assert.Equal(GraphicsPresetId.Medium, id);
        Assert.Equal("SANDBOX_GRAPHICS の値 'ultra' は使えないため Medium で撮影する", warning);
    }
}
