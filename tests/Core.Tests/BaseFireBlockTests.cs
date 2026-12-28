using SandBox.Core;

namespace Core.Tests;

/// <summary>base:fire（火）が、実の mods/base から読み込まれ、色・不透明・動きの定義が指定どおりであることを確かめる。</summary>
public class BaseFireBlockTests
{
    private static string RealModsRoot()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null && !File.Exists(Path.Combine(dir.FullName, "project.godot"))) dir = dir.Parent;
        Assert.NotNull(dir);
        return Path.Combine(dir!.FullName, "mods");
    }

    private static (LoadReport report, BlockRegistry blocks, BehaviorRegistry behaviors) Load()
    {
        var report = new LoadReport();
        var blocks = new BlockRegistry();
        var behaviors = new BehaviorRegistry();
        new ModLoader(blocks, new ItemRegistry(), report, behaviors, new AnimationRegistry()).LoadMods(RealModsRoot());
        return (report, blocks, behaviors);
    }

    [Fact]
    public void Fire_IsRegistered()
    {
        var (_, blocks, _) = Load();
        Assert.True(blocks.TryIdOf("base:fire", out _), "base:fire が登録されていません");
    }

    [Fact]
    public void Fire_HasOrangeColor_AndIsNotOpaque()
    {
        var (_, blocks, _) = Load();

        var def = blocks.Get(blocks.IdOf("base:fire"));
        Assert.False(def.IsOpaque);
        Assert.Equal(new Color32(240, 120, 30), def.Color);
    }

    [Fact]
    public void Fire_UsesFireBehavior_WithoutLoadWarnings()
    {
        var (report, blocks, behaviors) = Load();

        var def = blocks.Get(blocks.IdOf("base:fire"));
        Assert.NotNull(def.Behavior);
        Assert.Empty(report.Warnings);
        Assert.True(behaviors.TryGet("base:fire", out _), "base:fire の behavior が登録されていません");
    }
}
