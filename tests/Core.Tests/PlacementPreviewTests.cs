using SandBox.Core;
using Xunit;

namespace Core.Tests;

public class PlacementPreviewTests
{
    [Fact]
    public void Default_IsOn()
    {
        var preview = new PlacementPreview();
        Assert.True(preview.Enabled);
    }

    [Fact]
    public void Toggle_TurnsOffThenBackOn()
    {
        var preview = new PlacementPreview();

        Assert.False(preview.Toggle());
        Assert.False(preview.Enabled);

        Assert.True(preview.Toggle());
        Assert.True(preview.Enabled);
    }
}
