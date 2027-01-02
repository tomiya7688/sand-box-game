using SandBox.Core;
using Xunit;

namespace Core.Tests;

// ModLoader.LoadRecipes: mods/<ns>/recipes/*.json を読み、材料と完成品の項目を解決して RecipeRegistry に入れる。
public class RecipeLoaderTests : IDisposable
{
    private readonly string _tmp = Path.Combine(Path.GetTempPath(), "recipeload_" + Guid.NewGuid().ToString("N"));

    public void Dispose()
    {
        if (Directory.Exists(_tmp)) Directory.Delete(_tmp, true);
    }

    private static string RealModsRoot()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null && !File.Exists(Path.Combine(dir.FullName, "project.godot"))) dir = dir.Parent;
        Assert.NotNull(dir);
        return Path.Combine(dir!.FullName, "mods");
    }

    // mod フォルダ base に、項目 oak_log_item と planks_item を置いて読む
    private string WriteMod(string recipeFileName, string recipeJson)
    {
        var mod = Path.Combine(_tmp, "base");
        var items = Path.Combine(mod, "items");
        var recipes = Path.Combine(mod, "recipes");
        Directory.CreateDirectory(items);
        Directory.CreateDirectory(recipes);
        File.WriteAllText(Path.Combine(items, "oak_log_item.json"), "{\"id\":\"base:oak_log_item\"}");
        File.WriteAllText(Path.Combine(items, "planks_item.json"), "{\"id\":\"base:planks_item\"}");
        File.WriteAllText(Path.Combine(recipes, recipeFileName), recipeJson);
        return _tmp;
    }

    private static (ModLoader Loader, LoadReport Report, RecipeRegistry Recipes) Load(string modsRoot)
    {
        var report = new LoadReport();
        var recipes = new RecipeRegistry();
        var loader = new ModLoader(new BlockRegistry(), new ItemRegistry(), report, new BehaviorRegistry(), new AnimationRegistry(),
            new StructureLibrary(), new BiomeRegistry(), recipes);
        loader.LoadMods(modsRoot);
        return (loader, report, recipes);
    }

    private const string ValidRecipe =
        "{\"id\":\"base:planks\",\"station\":\"base:workbench\"," +
        "\"ingredients\":[{\"item\":\"base:oak_log_item\",\"count\":1}]," +
        "\"result\":{\"item\":\"base:planks_item\",\"count\":4}}";

    [Fact]
    public void ValidRecipeFile_IsRegistered_WithResolvedItemIds()
    {
        var root = WriteMod("planks.json", ValidRecipe);

        var (_, report, recipes) = Load(root);

        // 作業台に一致する craft が無い警告は別の仕様（StationMatchWarningTests）。ここでは読み込みエラーだけを見る
        Assert.DoesNotContain(report.Warnings, w => w.Contains("recipes") && !w.Contains("作業台"));
        Assert.Equal(1, recipes.Count);
        var def = recipes.Get("base:planks");
        Assert.Equal("base:workbench", def.Station);
        Assert.Equal(new RecipeIngredient(0, 1), Assert.Single(def.Ingredients));
        Assert.Equal(new RecipeIngredient(1, 4), def.Result);
    }

    [Fact]
    public void InvalidRecipeFile_IsSkipped_WithWarningNamingFileAndKey()
    {
        var root = WriteMod("bad.json", ValidRecipe.Replace("\"count\":4}", "\"count\":0}"));

        var (_, report, recipes) = Load(root);

        Assert.Equal(0, recipes.Count);
        var warning = Assert.Single(report.Warnings, w => w.Contains("bad.json"));
        Assert.Contains("count", warning);
    }

    [Fact]
    public void RecipeWithUnknownKey_IsSkipped_WithWarningNamingKey()
    {
        var root = WriteMod("planks.json", ValidRecipe.Replace("\"id\":\"base:planks\",", "\"id\":\"base:planks\",\"time\":3,"));

        var (_, report, recipes) = Load(root);

        Assert.Equal(0, recipes.Count);
        Assert.Contains(report.Warnings, w => w.Contains("planks.json") && w.Contains("time"));
    }

    [Fact]
    public void RecipeWithUnknownItem_IsSkipped_WithWarningNamingItem()
    {
        var root = WriteMod("planks.json", ValidRecipe.Replace("base:oak_log_item", "base:missing_item"));

        var (_, report, recipes) = Load(root);

        Assert.Equal(0, recipes.Count);
        Assert.Contains(report.Warnings, w => w.Contains("planks.json") && w.Contains("base:missing_item"));
    }

    [Fact]
    public void DuplicateRecipeId_KeepsFirstByFileName_AndWarns()
    {
        var root = WriteMod("a.json", ValidRecipe);
        File.WriteAllText(Path.Combine(root, "base", "recipes", "b.json"), ValidRecipe.Replace("\"count\":4}", "\"count\":2}"));

        var (_, report, recipes) = Load(root);

        Assert.Equal(1, recipes.Count);
        Assert.Equal(4, recipes.Get("base:planks").Result.Count);
        Assert.Contains(report.Warnings, w => w.Contains("b.json") && w.Contains("base:planks"));
    }

    [Fact]
    public void BaseModRecipesFolder_IfPresent_LoadsWithoutRecipeWarnings()
    {
        var recipesDir = Path.Combine(RealModsRoot(), "base", "recipes");
        var expected = Directory.Exists(recipesDir)
            ? Directory.GetFiles(recipesDir, "*.json").Length
            : 0;

        var (_, report, recipes) = Load(RealModsRoot());

        Assert.DoesNotContain(report.Warnings, w => w.Contains("recipes"));
        Assert.Equal(expected, recipes.Count);
    }
}
