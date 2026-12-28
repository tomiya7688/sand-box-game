using SandBox.Core;

namespace Core.Tests;

/// <summary>base:bread（パン）が、実の mods/base から読み込まれ、空腹を 5 回復する行動定義を持つことを確かめる（#310）。</summary>
public class BaseBreadItemTests
{
    private static string RealModsRoot()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null && !File.Exists(Path.Combine(dir.FullName, "project.godot"))) dir = dir.Parent;
        Assert.NotNull(dir);
        return Path.Combine(dir!.FullName, "mods");
    }

    private static (LoadReport report, ItemRegistry items, BehaviorRegistry behaviors) Load()
    {
        var report = new LoadReport();
        var items = new ItemRegistry();
        var behaviors = new BehaviorRegistry();
        new ModLoader(new BlockRegistry(), items, report, behaviors, new AnimationRegistry()).LoadMods(RealModsRoot());
        return (report, items, behaviors);
    }

    [Fact]
    public void Bread_IsRegistered()
    {
        var (_, items, _) = Load();

        Assert.True(items.TryIdOf("base:bread", out _), "base:bread が登録されていません");
    }

    [Fact]
    public void Bread_BehaviorRestoresFiveHunger_WithoutLoadWarnings()
    {
        var (report, _, behaviors) = Load();

        Assert.Empty(report.Warnings);
        Assert.True(behaviors.TryGet("base:bread", out var def), "base:bread の行動定義が登録されていません");
        var effects = def!.States.Values.SelectMany(s => s.OnEnter).OfType<RestoreHungerEffect>().ToList();
        Assert.Single(effects);
        Assert.Equal(5, effects[0].Amount);
    }
}
