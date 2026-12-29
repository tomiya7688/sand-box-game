using SandBox.Core;
using Xunit;

namespace Core.Tests;

/// <summary>
/// 実の mods/base から作業台 station（base:workbench）のレシピが読み込まれ、
/// station 不一致の警告が出ないことを確かめる（最小版 #308）。
/// </summary>
public class WorkbenchStationTests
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

    [Fact]
    public void WorkbenchItem_IsRegistered()
    {
        var (_, items, _) = Load();
        Assert.True(items.TryIdOf("base:workbench_item", out _));
    }

    [Theory]
    [InlineData("base:planks")]
    [InlineData("base:ladder")]
    [InlineData("base:slab")]
    public void KnownBaseRecipes_UseWorkbenchStation(string recipeId)
    {
        var (_, _, recipes) = Load();
        Assert.True(recipes.TryGet(recipeId, out var def), $"レシピ {recipeId} が読み込まれていません");
        Assert.Equal("base:workbench", def!.Station);
    }

    [Fact]
    public void BaseRecipes_WithWorkbenchStation_AreLoadedFromRealMods()
    {
        var (report, _, recipes) = Load();
        var atWorkbench = recipes.All.Where(r => r.Station == "base:workbench").ToList();
        Assert.NotEmpty(atWorkbench);
        Assert.DoesNotContain(report.Warnings, w => w.Contains("作業台 base:workbench"));
    }
}
