using SandBox.Core;

namespace Core.Tests;

/// <summary>
/// 実の mods/base から作業台のアイテムと木材→板のレシピ（#308）が読み込まれることを確かめる。
/// 項目: base:workbench_item、base:oak_log_item、base:planks_item。レシピ: base:planks（station base:workbench）。
/// </summary>
public class WorkbenchCraftDataTests
{
    private static string RealModsRoot()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null && !File.Exists(Path.Combine(dir.FullName, "project.godot"))) dir = dir.Parent;
        Assert.NotNull(dir);
        return Path.Combine(dir!.FullName, "mods");
    }

    private static (LoadReport report, ItemRegistry items, RecipeRegistry recipes) Load()
    {
        var report = new LoadReport();
        var items = new ItemRegistry();
        var recipes = new RecipeRegistry();
        new ModLoader(new BlockRegistry(), items, report, new BehaviorRegistry(), new AnimationRegistry(),
            new StructureLibrary(), new BiomeRegistry(), recipes).LoadMods(RealModsRoot());
        return (report, items, recipes);
    }

    [Theory]
    [InlineData("base:workbench_item")]
    [InlineData("base:oak_log_item")]
    [InlineData("base:planks_item")]
    public void CraftItem_IsRegistered(string name)
    {
        var (_, items, _) = Load();
        Assert.True(items.TryIdOf(name, out _), $"{name} が登録されていません");
    }

    [Fact]
    public void PlanksRecipe_ParsesWithWorkbenchStation()
    {
        var (report, _, recipes) = Load();

        Assert.True(recipes.TryGet("base:planks", out var def), "レシピ base:planks が読み込まれていません");
        Assert.Equal("base:workbench", def!.Station);
        Assert.DoesNotContain(report.Warnings, w => w.Contains("planks.json"));
    }
}
