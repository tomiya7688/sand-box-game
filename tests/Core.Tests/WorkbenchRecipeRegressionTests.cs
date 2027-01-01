using SandBox.Core;
using Xunit;

namespace Core.Tests;

/// <summary>
/// 課題 #308: 作業台の近くで材料が一致したときだけ、材料を消費して結果を生成する。
/// 実の mods/base のパン（base:bread: 小麦 3 → パン 1）と はしご（base:ladder: 板 7 → はしご 3）の計画を確かめる。
/// 既存の WorkbenchRealModCraftTests は板（丸太 1 → 板 4）だけを見ている。
/// </summary>
public class WorkbenchRecipeRegressionTests
{
    private static string RealModsRoot()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null && !File.Exists(Path.Combine(dir.FullName, "project.godot"))) dir = dir.Parent;
        Assert.NotNull(dir);
        return Path.Combine(dir!.FullName, "mods");
    }

    private static (ItemRegistry items, RecipeRegistry recipes, World world) Load()
    {
        var blocks = new BlockRegistry();
        var items = new ItemRegistry();
        var recipes = new RecipeRegistry();
        new ModLoader(blocks, items, new LoadReport(), new BehaviorRegistry(), new AnimationRegistry(),
            new StructureLibrary(), new BiomeRegistry(), recipes).LoadMods(RealModsRoot());
        var world = new World(blocks);
        world.AddChunk(new Chunk(new ChunkPos(0, 0)));
        return (items, recipes, world);
    }

    private static readonly WorldPos Origin = new(4, 10, 4);

    [Fact]
    public void BreadCraft_WithThreeWheat_TakesThreeWheatAndGivesOneBread()
    {
        var (items, recipes, world) = Load();
        Assert.True(items.TryIdOf("base:wheat", out _));
        Assert.True(items.TryIdOf("base:bread", out _));
        var planner = new EffectPlanner(world, items, recipes);
        var actor = new PlayerState(Origin);
        actor.Add("base:wheat", 3);

        var plan = planner.TryPlan(Origin, new StateEffect[] { new CraftEffect("base:workbench") }, actor);

        Assert.NotNull(plan);
        Assert.Equal(new PlannedEdit[] { new ItemEdit("base:wheat", -3), new ItemEdit("base:bread", 1) }, plan!);
    }

    [Fact]
    public void BreadCraft_WithTwoWheat_FailsPlanAndChangesNothing()
    {
        var (items, recipes, world) = Load();
        var planner = new EffectPlanner(world, items, recipes);
        var actor = new PlayerState(Origin);
        actor.Add("base:wheat", 2);

        var plan = planner.TryPlan(Origin, new StateEffect[] { new CraftEffect("base:workbench") }, actor);

        Assert.Null(plan);
        Assert.Equal(2, actor.Count("base:wheat"));
    }

    [Fact]
    public void LadderCraft_WithSevenPlanks_TakesSevenPlanksAndGivesThreeLadders()
    {
        var (items, recipes, world) = Load();
        Assert.True(items.TryIdOf("base:planks_item", out _));
        Assert.True(items.TryIdOf("base:ladder_item", out _));
        var planner = new EffectPlanner(world, items, recipes);
        var actor = new PlayerState(Origin);
        actor.Add("base:planks_item", 7);

        var plan = planner.TryPlan(Origin, new StateEffect[] { new CraftEffect("base:workbench") }, actor);

        Assert.NotNull(plan);
        Assert.Equal(new PlannedEdit[] { new ItemEdit("base:planks_item", -7), new ItemEdit("base:ladder_item", 3) }, plan!);
    }

    [Fact]
    public void LadderCraft_WithSixPlanks_FailsPlan()
    {
        var (items, recipes, world) = Load();
        var planner = new EffectPlanner(world, items, recipes);
        var actor = new PlayerState(Origin);
        actor.Add("base:planks_item", 6);

        var plan = planner.TryPlan(Origin, new StateEffect[] { new CraftEffect("base:workbench") }, actor);

        Assert.Null(plan);
    }

    [Fact]
    public void WorkbenchRecipes_DoNotCraftAtAnotherStation()
    {
        var (items, recipes, world) = Load();
        var planner = new EffectPlanner(world, items, recipes);
        var actor = new PlayerState(Origin);
        actor.Add("base:wheat", 3);

        var plan = planner.TryPlan(Origin, new StateEffect[] { new CraftEffect("base:no_such_station") }, actor);

        Assert.Null(plan);
    }
}
