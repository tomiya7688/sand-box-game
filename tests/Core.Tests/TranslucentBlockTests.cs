using SandBox.Core;
using Xunit;

namespace Core.Tests;

public class TranslucentBlockTests
{
    [Fact]
    public void IsTranslucent_DefaultsToNonOpaqueCube_AndCanBeOverridden()
    {
        var cube = new BlockDefinition("t:glass", false, default);
        Assert.True(cube.IsTranslucent);
        Assert.False((cube with { Translucent = false }).IsTranslucent);
        Assert.False((cube with { IsOpaque = true }).IsTranslucent);
        Assert.False((cube with { Liquid = true }).IsTranslucent);
    }
}
