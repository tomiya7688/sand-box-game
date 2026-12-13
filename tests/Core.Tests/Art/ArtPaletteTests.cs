using SandBox.Core.Art;

namespace Core.Tests;

// 既定パレットを守る。
public class ArtPaletteTests
{
    [Fact]
    public void Default_Has16DistinctOpaqueColors()
    {
        Assert.Equal(16, ArtPalette.Default.Count);
        Assert.Equal(16, ArtPalette.Default.Distinct().Count());
        Assert.All(ArtPalette.Default, color => Assert.Equal(255, color.A));
    }

    [Fact]
    public void Default_StartsWithBlackThenWhite()
    {
        Assert.Equal(new ArtColor(0, 0, 0, 255), ArtPalette.Default[0]);
        Assert.Equal(new ArtColor(255, 255, 255, 255), ArtPalette.Default[1]);
    }
}
