using SandBox.Core;

namespace Core.Tests;

/// <summary>
/// 実の mods/base からかまど（#468）が読み込まれることを確かめる。
/// ブロック: base:furnace。項目: base:cobblestone_item。レシピ: base:smelt_stone（station base:furnace、丸石 1 → 石 1）。
/// </summary>
public class FurnaceSmeltDataTests
{
    private static string RealModsRoot()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null && !File.Exists(Path.Combine(dir.FullName, "project.godot"))) dir = dir.Parent;
        Assert.NotNull(dir);
        return Path.Combine(dir!.FullName, "mods");
    }

    private static (LoadReport report, BlockRegistry blocks, ItemRegistry items, RecipeRegistry recipes) Load()
    {
        var report = new LoadReport();
        var blocks = new BlockRegistry();
        var items = new ItemRegistry();
        var recipes = new RecipeRegistry();
        new ModLoader(blocks, items, report, new BehaviorRegistry(), new AnimationRegistry(),
            new StructureLibrary(), new BiomeRegistry(), recipes).LoadMods(RealModsRoot());
        return (report, blocks, items, recipes);
    }

    [Fact]
    public void FurnaceBlock_IsRegistered()
    {
        var (_, blocks, _, _) = Load();
        Assert.True(blocks.TryIdOf("base:furnace", out _), "base:furnace が登録されていません");
    }

    [Fact]
    public void CobblestoneItem_IsRegistered()
    {
        var (_, _, items, _) = Load();
        Assert.True(items.TryIdOf("base:cobblestone_item", out _), "base:cobblestone_item が登録されていません");
    }

    [Fact]
    public void SmeltStoneRecipe_ParsesWithFurnaceStation_AndSpecCounts()
    {
        var (report, _, items, recipes) = Load();

        Assert.True(recipes.TryGet("base:smelt_stone", out var def), "レシピ base:smelt_stone が読み込まれていません");
        Assert.Equal("base:furnace", def!.Station);
        Assert.True(items.TryIdOf("base:cobblestone_item", out var cobble));
        Assert.True(items.TryIdOf("base:stone_item", out var stone));
        Assert.Equal(new[] { new RecipeIngredient(cobble, 1) }, def.Ingredients);
        Assert.Equal(new RecipeIngredient(stone, 1), def.Result);
        Assert.DoesNotContain(report.Warnings, w => w.Contains("smelt_stone.json"));
    }
}
