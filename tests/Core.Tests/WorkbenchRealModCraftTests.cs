using SandBox.Core;

namespace Core.Tests;

/// <summary>
/// 実の mods/base を読み、作業台（base:workbench）の craft で板が作られることを確かめる。
/// レシピ base:planks（丸太 1 → 板 4、station base:workbench）が、読込から計画まで通ることを見る。
/// </summary>
public class WorkbenchRealModCraftTests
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
    public void PlanksRecipe_HasWorkbenchStation_InRealMods()
    {
        var (_, _, _, recipes) = Load();

        Assert.True(recipes.TryGet("base:planks", out var def), "レシピ base:planks が読み込まれていません");
        Assert.Equal("base:workbench", def!.Station);
    }

    [Fact]
    public void WorkbenchCraft_WithOakLog_PlansPlanksFromRealMods()
    {
        var (_, blocks, items, recipes) = Load();
        Assert.True(items.TryIdOf("base:oak_log_item", out _), "base:oak_log_item が登録されていません");
        Assert.True(items.TryIdOf("base:planks_item", out _), "base:planks_item が登録されていません");

        var world = new World(blocks);
        world.AddChunk(new Chunk(new ChunkPos(0, 0)));
        var planner = new EffectPlanner(world, items, recipes);
        var origin = new WorldPos(4, 10, 4);
        var actor = new PlayerState(origin, statDefs: StatTestSupport.Base);
        actor.Add("base:oak_log_item", 1);

        var plan = planner.TryPlan(origin, new StateEffect[] { new CraftEffect("base:workbench") }, actor);

        Assert.NotNull(plan);
        Assert.Contains(plan!, e => e is ItemEdit { Item: "base:oak_log_item", Delta: -1 });
        Assert.Contains(plan!, e => e is ItemEdit { Item: "base:planks_item", Delta: 4 });
    }
}
