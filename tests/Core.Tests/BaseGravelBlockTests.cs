using SandBox.Core;

namespace Core.Tests;

/// <summary>base:gravel（砂利）が、実の mods/base から読み込まれ、色と不透明が指定どおりであることを確かめる。</summary>
public class BaseGravelBlockTests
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
    public void Gravel_IsRegistered()
    {
        var (_, blocks) = Load();
        Assert.True(blocks.TryIdOf("base:gravel", out _), "base:gravel が登録されていません");
    }

    [Fact]
    public void Gravel_HasGrayBrownColor_AndIsOpaque()
    {
        var (_, blocks) = Load();

        var def = blocks.Get(blocks.IdOf("base:gravel"));
        Assert.True(def.IsOpaque);
        Assert.Equal(new Color32(140, 132, 124), def.Color);
    }

    // #92: 砂利は重力（支えを失うと落ちる）の行動を持つ。それ以外は素の立方体のまま。
    [Fact]
    public void Gravel_IsPlainCube_WithGravityBehaviorOnly()
    {
        var (report, blocks) = Load();

        var def = blocks.Get(blocks.IdOf("base:gravel"));
        Assert.Null(def.Shape);
        Assert.Null(def.Texture);
        Assert.Equal("base:gravity", def.Behavior);
        Assert.False(def.Liquid);
        Assert.Empty(report.Warnings);
    }
}
