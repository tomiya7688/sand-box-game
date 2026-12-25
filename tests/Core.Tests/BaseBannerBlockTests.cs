using SandBox.Core;

namespace Core.Tests;

/// <summary>base:banner_*（旗・バナーの色違い）が、実の mods/base から読み込まれ、色と不透明が指定どおりであることを確かめる。</summary>
public class BaseBannerBlockTests
{
    private static readonly (string Id, Color32 Color)[] Banners =
    {
        ("base:banner_red", new Color32(180, 40, 40)),
        ("base:banner_blue", new Color32(45, 70, 170)),
        ("base:banner_green", new Color32(60, 130, 50)),
        ("base:banner_yellow", new Color32(230, 200, 60)),
        ("base:banner_white", new Color32(235, 235, 232)),
        ("base:banner_black", new Color32(30, 30, 30)),
    };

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
    public void Banners_AreAllRegistered()
    {
        var (_, blocks) = Load();
        foreach (var (id, _) in Banners)
            Assert.True(blocks.TryIdOf(id, out _), $"{id} が登録されていません");
    }

    [Fact]
    public void Banners_HaveTheirColor_AndAreNotOpaque()
    {
        var (_, blocks) = Load();
        foreach (var (id, color) in Banners)
        {
            var def = blocks.Get(blocks.IdOf(id));
            Assert.False(def.IsOpaque, $"{id} は不透明であってはいけません");
            Assert.Equal(color, def.Color);
        }
    }

    [Fact]
    public void Banners_HaveShape_WithoutBehaviorOrTexture_AndNoWarnings()
    {
        var (report, blocks) = Load();
        foreach (var (id, _) in Banners)
        {
            var def = blocks.Get(blocks.IdOf(id));
            Assert.NotNull(def.Shape);
            Assert.Null(def.Texture);
            Assert.Null(def.Behavior);
            Assert.False(def.Liquid);
        }
        Assert.Empty(report.Warnings);
    }
}
