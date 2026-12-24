using SandBox.Core;

namespace Core.Tests;

/// <summary>base:cobblestone（丸石）が、実の mods/base から読み込まれ、色と不透明が指定どおりであることを確かめる。</summary>
public class BaseCobblestoneBlockTests
{
    private static string RealModsRoot()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null && !File.Exists(Path.Combine(dir.FullName, "project.godot"))) dir = dir.Parent;
        Assert.NotNull(dir);
        return Path.Combine(dir!.FullName, "mods");
    }

    private static (LoadReport report, BlockRegistry blocks) Load()
    {
        var report = new LoadReport();
        var blocks = new BlockRegistry();
        new ModLoader(blocks, new ItemRegistry(), report, new BehaviorRegistry(), new AnimationRegistry()).LoadMods(RealModsRoot());
        return (report, blocks);
    }

    [Fact]
    public void Cobblestone_IsRegistered()
    {
        var (_, blocks) = Load();
        Assert.True(blocks.TryIdOf("base:cobblestone", out _), "base:cobblestone が登録されていません");
    }

    [Fact]
    public void Cobblestone_HasGrayStoneColor_AndIsOpaque()
    {
        var (_, blocks) = Load();

        var def = blocks.Get(blocks.IdOf("base:cobblestone"));
        Assert.True(def.IsOpaque);
        Assert.Equal(new Color32(120, 120, 120), def.Color);
    }

    [Fact]
    public void Cobblestone_IsPlainCube_WithoutTextureOrBehavior()
    {
        var (report, blocks) = Load();

        var def = blocks.Get(blocks.IdOf("base:cobblestone"));
        Assert.Null(def.Shape);
        Assert.Null(def.Texture);
        Assert.Null(def.Behavior);
        Assert.False(def.Liquid);
        Assert.Empty(report.Warnings);
    }
}
