using SandBox.Core;

namespace Core.Tests;

/// <summary>食べ物の回復量（空腹）が、実の mods/base の行動定義で仕様どおりであることを確かめる（player-survival-numbers §2）。</summary>
public class BaseFoodItemTests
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

    [Theory]
    [InlineData("base:wheat", 3)]        // 生の作物
    [InlineData("base:raw_meat", 2)]     // 生の肉
    [InlineData("base:raw_fish", 2)]     // 生の魚
    [InlineData("base:cooked_meat", 8)]  // 焼いた肉
    [InlineData("base:cooked_fish", 8)]  // 焼いた魚
    [InlineData("base:cooked_dish", 10)] // 料理
    public void Food_RestoresSpecifiedHunger_WithoutLoadWarnings(string id, int expected)
    {
        var (report, items, behaviors) = Load();

        Assert.Empty(report.Warnings);
        Assert.True(items.TryIdOf(id, out _), $"{id} が登録されていません");
        Assert.True(behaviors.TryGet(id, out var def), $"{id} の行動定義が登録されていません");
        var effects = def!.States.Values.SelectMany(s => s.OnEnter).OfType<RestoreHungerEffect>().ToList();
        Assert.Single(effects);
        Assert.Equal(expected, effects[0].Amount);
    }
}
