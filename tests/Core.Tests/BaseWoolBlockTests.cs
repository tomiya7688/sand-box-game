using SandBox.Core;

namespace Core.Tests;

/// <summary>base:wool（羊毛）が、実の mods/base から読み込まれ、色と不透明が指定どおりであることを確かめる。</summary>
public class BaseWoolBlockTests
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
    public void Wool_IsRegistered()
    {
        var (_, blocks) = Load();
        Assert.True(blocks.TryIdOf("base:wool", out _), "base:wool が登録されていません");
    }

    [Fact]
    public void Wool_HasLightGreyColor_AndIsOpaque()
    {
        var (_, blocks) = Load();

        var def = blocks.Get(blocks.IdOf("base:wool"));
        Assert.True(def.IsOpaque);
        Assert.Equal(new Color32(235, 235, 232), def.Color);
    }

    [Fact]
    public void Wool_IsPlainCube_WithoutTextureOrBehavior()
    {
        var (report, blocks) = Load();

        var def = blocks.Get(blocks.IdOf("base:wool"));
        Assert.Null(def.Shape);
        Assert.Null(def.Texture);
        Assert.Null(def.Behavior);
        Assert.False(def.Liquid);
        Assert.Empty(report.Warnings);
    }
}
