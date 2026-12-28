using SandBox.Core;
using Xunit;

namespace Core.Tests;

// 効果 craft の実行（#308）。EffectPlanner が station に一致するレシピを選び、材料の取り出しと完成品の付与を計画する。
// ID はこのテスト専用の架空のもの。
public class CraftPlanTests
{
    private const string Bench = "zz:bench";
    private const string Log = "zz:log_item";
    private const string Plank = "zz:plank_item";
    private const string Stone = "zz:stone_item";
    private static readonly WorldPos P = new(4, 10, 4);

    private sealed class Rig
    {
        public EffectPlanner Planner { get; }
        public RecipeRegistry Recipes { get; } = new();
        public ushort LogId { get; }
        public ushort PlankId { get; }
        public ushort StoneId { get; }

        public Rig()
        {
            var blocks = new BlockRegistry();
            blocks.Register(new BlockDefinition("zz:solid", true, new Color32(1, 2, 3)));
            var world = new World(blocks);
            world.AddChunk(new Chunk(new ChunkPos(0, 0)));

            var items = new ItemRegistry();
            LogId = items.Register(new ItemDefinition(Log, null));
            PlankId = items.Register(new ItemDefinition(Plank, null));
            StoneId = items.Register(new ItemDefinition(Stone, null));

            Planner = new EffectPlanner(world, items, Recipes);
        }

        // 丸太 1 → 板 4（作業台）
        public RecipeDefinition PlanksRecipe(string id = "zz:planks") =>
            new(id, Bench, new[] { new RecipeIngredient(LogId, 1) }, new RecipeIngredient(PlankId, 4));
    }

    private static PlayerState ActorWith(params (string Item, int Count)[] items)
    {
        var player = new PlayerState(P, statDefs: StatTestSupport.Base);
        // 個数 0 の Add は例外になるので、0 はそのまま持たない
        foreach (var (item, count) in items) if (count > 0) player.Add(item, count);
        return player;
    }

    [Fact]
    public void Craft_WithEnoughIngredients_TakesIngredientsAndGivesResult()
    {
        var rig = new Rig();
        rig.Recipes.Register(rig.PlanksRecipe());

        var plan = rig.Planner.TryPlan(P, new StateEffect[] { new CraftEffect(Bench) }, ActorWith((Log, 2)));

        Assert.NotNull(plan);
        Assert.Equal(new PlannedEdit[] { new ItemEdit(Log, -1), new ItemEdit(Plank, 4) }, plan!);
    }

    [Fact]
    public void Craft_MissingIngredient_FailsPlan()
    {
        var rig = new Rig();
        rig.Recipes.Register(rig.PlanksRecipe());

        var plan = rig.Planner.TryPlan(P, new StateEffect[] { new CraftEffect(Bench) }, ActorWith((Log, 0)));

        Assert.Null(plan);
    }

    [Fact]
    public void Craft_NoRecipeForStation_FailsPlan()
    {
        var rig = new Rig();
        rig.Recipes.Register(rig.PlanksRecipe());

        var plan = rig.Planner.TryPlan(P, new StateEffect[] { new CraftEffect("zz:other_bench") }, ActorWith((Log, 5)));

        Assert.Null(plan);
    }

    [Fact]
    public void Craft_WithoutActor_FailsPlan()
    {
        var rig = new Rig();
        rig.Recipes.Register(rig.PlanksRecipe());

        Assert.Null(rig.Planner.TryPlan(P, new StateEffect[] { new CraftEffect(Bench) }, null));
    }

    [Fact]
    public void Craft_PicksFirstCraftableRecipeInIdOrder()
    {
        var rig = new Rig();
        // "zz:a" は石を要るが持ち物には無い。"zz:b" は丸太で作れるので、登録順によらず ID 順で選ばれる
        rig.Recipes.Register(new RecipeDefinition("zz:b", Bench, new[] { new RecipeIngredient(rig.LogId, 1) }, new RecipeIngredient(rig.PlankId, 4)));
        rig.Recipes.Register(new RecipeDefinition("zz:a", Bench, new[] { new RecipeIngredient(rig.StoneId, 1) }, new RecipeIngredient(rig.PlankId, 1)));

        var plan = rig.Planner.TryPlan(P, new StateEffect[] { new CraftEffect(Bench) }, ActorWith((Log, 1)));

        Assert.NotNull(plan);
        Assert.Equal(new PlannedEdit[] { new ItemEdit(Log, -1), new ItemEdit(Plank, 4) }, plan!);
    }

    [Fact]
    public void Craft_ResultWouldOverflowInventory_FailsPlanAndChangesNothing()
    {
        var rig = new Rig();
        rig.Recipes.Register(rig.PlanksRecipe());
        var actor = new PlayerState(P, new Dictionary<string, int> { [Log] = 1, [Plank] = int.MaxValue }, statDefs: StatTestSupport.Base);

        var plan = rig.Planner.TryPlan(P, new StateEffect[] { new CraftEffect(Bench) }, actor);

        Assert.Null(plan);
        Assert.Equal(1, actor.Count(Log));
        Assert.Equal(int.MaxValue, actor.Count(Plank));
    }

    [Fact]
    public void Craft_SameIngredientOnTwoLines_SumsCountsAndFailsWhenShort()
    {
        var rig = new Rig();
        // 原木×2 と 原木×2 を別の行に書いたレシピ（合計 4 本が要る）。持ち数 3 では成立しない
        rig.Recipes.Register(new RecipeDefinition("zz:dup", Bench,
            new[] { new RecipeIngredient(rig.LogId, 2), new RecipeIngredient(rig.LogId, 2) },
            new RecipeIngredient(rig.PlankId, 4)));
        var actor = ActorWith((Log, 3));

        var plan = rig.Planner.TryPlan(P, new StateEffect[] { new CraftEffect(Bench) }, actor);

        Assert.Null(plan);
        Assert.Equal(3, actor.Count(Log));
        Assert.Equal(0, actor.Count(Plank));
    }

    [Fact]
    public void Craft_SameIngredientOnTwoLines_EnoughCountPlansOneLogMinusFourAndOnePlank()
    {
        var rig = new Rig();
        // 原木×2 と 原木×2 を別の行に書いたレシピ（合計 4 本が要る）。持ち数 4 ならちょうど成立する
        rig.Recipes.Register(new RecipeDefinition("zz:dup", Bench,
            new[] { new RecipeIngredient(rig.LogId, 2), new RecipeIngredient(rig.LogId, 2) },
            new RecipeIngredient(rig.PlankId, 1)));
        var actor = ActorWith((Log, 4));

        var plan = rig.Planner.TryPlan(P, new StateEffect[] { new CraftEffect(Bench) }, actor);

        Assert.NotNull(plan);
        Assert.Equal(new PlannedEdit[] { new ItemEdit(Log, -4), new ItemEdit(Plank, 1) }, plan!);
    }
}
