using SandBox.Core;
using Xunit;

namespace Core.Tests;

public class TranslucentBlockTests
{
    [Fact]
    public void IsTranslucent_DefaultsToFalse_AndCanBeSet()
    {
        var cube = new BlockDefinition("t:glass", false, default);
        Assert.False(cube.IsTranslucent);
        Assert.True((cube with { Translucent = true }).IsTranslucent);
        Assert.False((cube with { Translucent = false }).IsTranslucent);
        Assert.False((cube with { IsOpaque = true }).IsTranslucent);
        Assert.False((cube with { Liquid = true }).IsTranslucent);
    }

    [Theory]
    [InlineData("base:glass", true)]
    [InlineData("base:glass_pane", true)]
    [InlineData("base:leaves", false)]
    public void BaseBlocks_SetTranslucencyAsIntended(string id, bool expected)
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null && !File.Exists(Path.Combine(dir.FullName, "project.godot"))) dir = dir.Parent;
        Assert.NotNull(dir);
        var blocks = new BlockRegistry();
        new ModLoader(blocks, new ItemRegistry(), new LoadReport(), new BehaviorRegistry(), new AnimationRegistry())
            .LoadMods(Path.Combine(dir!.FullName, "mods"));
        Assert.Equal(expected, blocks.Get(blocks.IdOf(id)).IsTranslucent);
    }
}
