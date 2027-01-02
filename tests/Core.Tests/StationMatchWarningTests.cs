using SandBox.Core;
using Xunit;

namespace Core.Tests;

// レシピの station と作業台の craft.station が合わないときの読み込み警告（#308）。読み込みは止めず、警告だけ出す。ID はこのテスト専用の架空のもの。
public class StationMatchWarningTests : IDisposable
{
    private readonly string _tmp = Path.Combine(Path.GetTempPath(), "stationmatch_" + Guid.NewGuid().ToString("N"));

    public void Dispose()
    {
        if (Directory.Exists(_tmp)) Directory.Delete(_tmp, true);
    }

    // craft を 1 つ持つ行動定義（作業台）。station は craftStation。
    private static string Bench(string id, string craftStation) =>
        "{\"id\":\"" + id + "\",\"initial\":\"waiting\",\"states\":{"
        + "\"waiting\":{\"transitions\":[{\"when\":{\"player_interact\":true},\"to\":\"crafting\"}]},"
        + "\"crafting\":{\"on_enter\":[{\"craft\":{\"station\":\"" + craftStation + "\"}}],"
        + "\"transitions\":[{\"when\":{\"timer\":1},\"to\":\"waiting\"}]}}}";

    private const string Recipe =
        "{\"id\":\"zz:planks\",\"station\":\"{STATION}\"," +
        "\"ingredients\":[{\"item\":\"zz:log_item\",\"count\":1}]," +
        "\"result\":{\"item\":\"zz:planks_item\",\"count\":4}}";

    // mod フォルダ zz に項目、行動定義（behaviorJson があれば）、レシピ（recipeStation があれば）を置いて読む
    private LoadReport Load(string? behaviorJson, string? recipeStation)
    {
        var mod = Path.Combine(_tmp, "zz");
        var items = Path.Combine(mod, "items");
        var behaviors = Path.Combine(mod, "behaviors");
        var recipes = Path.Combine(mod, "recipes");
        Directory.CreateDirectory(items);
        Directory.CreateDirectory(behaviors);
        Directory.CreateDirectory(recipes);
        File.WriteAllText(Path.Combine(items, "log_item.json"), "{\"id\":\"zz:log_item\"}");
        File.WriteAllText(Path.Combine(items, "planks_item.json"), "{\"id\":\"zz:planks_item\"}");
        if (behaviorJson is not null) File.WriteAllText(Path.Combine(behaviors, "bench.json"), behaviorJson);
        if (recipeStation is not null) File.WriteAllText(Path.Combine(recipes, "planks.json"), Recipe.Replace("{STATION}", recipeStation));

        var report = new LoadReport();
        var loader = new ModLoader(new BlockRegistry(), new ItemRegistry(), report, new BehaviorRegistry(), new AnimationRegistry(),
            new StructureLibrary(), new BiomeRegistry(), new RecipeRegistry());
        loader.LoadMods(_tmp);
        return report;
    }

    [Fact]
    public void RecipeWithoutMatchingCraftEffect_WarnsNamingStation()
    {
        // 作業台は zz:other を craft するが、レシピは zz:bench を指す
        var report = Load(Bench("zz:bench", "zz:other"), "zz:bench");

        Assert.Contains(report.Warnings, w => w.Contains("planks.json") && w.Contains("zz:bench"));
    }

    [Fact]
    public void CraftEffectWithoutMatchingRecipe_WarnsNamingStation()
    {
        // レシピは zz:other を指すが、作業台は zz:bench を craft する
        var report = Load(Bench("zz:bench", "zz:bench"), "zz:other");

        Assert.Contains(report.Warnings, w => w.Contains("bench.json") && w.Contains("zz:bench"));
    }

    [Fact]
    public void CraftEffectWithNoRecipeAtAll_WarnsNamingStation()
    {
        var report = Load(Bench("zz:bench", "zz:bench"), null);

        Assert.Contains(report.Warnings, w => w.Contains("bench.json") && w.Contains("zz:bench"));
    }

    [Fact]
    public void MatchingRecipeAndCraftEffect_NoStationWarning()
    {
        var report = Load(Bench("zz:bench", "zz:bench"), "zz:bench");

        Assert.DoesNotContain(report.Warnings, w => w.Contains("zz:bench"));
    }

    [Fact]
    public void StationMismatch_DoesNotStopLoad()
    {
        // 警告だけで、行動定義もレシピも登録される
        var mod = Path.Combine(_tmp, "zz");
        Directory.CreateDirectory(Path.Combine(mod, "items"));
        Directory.CreateDirectory(Path.Combine(mod, "behaviors"));
        Directory.CreateDirectory(Path.Combine(mod, "recipes"));
        File.WriteAllText(Path.Combine(mod, "items", "log_item.json"), "{\"id\":\"zz:log_item\"}");
        File.WriteAllText(Path.Combine(mod, "items", "planks_item.json"), "{\"id\":\"zz:planks_item\"}");
        File.WriteAllText(Path.Combine(mod, "behaviors", "bench.json"), Bench("zz:bench", "zz:other"));
        File.WriteAllText(Path.Combine(mod, "recipes", "planks.json"), Recipe.Replace("{STATION}", "zz:bench"));

        var report = new LoadReport();
        var recipes = new RecipeRegistry();
        var behaviors = new BehaviorRegistry();
        var loader = new ModLoader(new BlockRegistry(), new ItemRegistry(), report, behaviors, new AnimationRegistry(),
            new StructureLibrary(), new BiomeRegistry(), recipes);
        loader.LoadMods(_tmp);

        Assert.True(behaviors.TryGet("zz:bench", out _));
        Assert.True(recipes.TryGet("zz:planks", out _));
        Assert.NotEmpty(report.Warnings);
    }
}
