using SandBox.Core;

namespace Core.Tests;

/// <summary>実の mods/base からパンのレシピ（#308）が読み込まれることを確かめる。レシピ: base:bread（station base:workbench、材料 base:wheat ×3、結果 base:bread ×1）。</summary>
public class BaseBreadRecipeTests
{
    private static string RealModsRoot()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null && !File.Exists(Path.Combine(dir.FullName, "project.godot"))) dir = dir.Parent;
        Assert.NotNull(dir);
        return Path.Combine(dir!.FullName, "mods");
    }

    [Fact]
    public void BreadRecipe_ParsesWithWorkbenchStation_AndSpecCounts()
    {
        var report = new LoadReport();
        var items = new ItemRegistry();
        var recipes = new RecipeRegistry();
        new ModLoader(new BlockRegistry(), items, report, new BehaviorRegistry(), new AnimationRegistry(),
            new StructureLibrary(), new BiomeRegistry(), recipes).LoadMods(RealModsRoot());

        Assert.True(recipes.TryGet("base:bread", out var def), "レシピ base:bread が読み込まれていません");
        Assert.Equal("base:workbench", def!.Station);
        Assert.True(items.TryIdOf("base:wheat", out var wheat));
        Assert.True(items.TryIdOf("base:bread", out var bread));
        Assert.Equal(new[] { new RecipeIngredient(wheat, 3) }, def.Ingredients);
        Assert.Equal(new RecipeIngredient(bread, 1), def.Result);
        Assert.DoesNotContain(report.Warnings, w => w.Contains("bread.json"));
    }
}
