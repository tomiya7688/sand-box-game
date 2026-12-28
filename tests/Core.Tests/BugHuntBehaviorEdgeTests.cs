using SandBox.Core;
using Xunit;

namespace Core.Tests;

// バグハント用の境界入力テスト（BehaviorEngine / EffectPlanner）。ID はこのテスト専用の架空のもの。
public class BugHuntBehaviorEdgeTests
{
    private static readonly Color32 Gray = new(128, 128, 128);
    private static readonly WorldPos P = new(4, 10, 4);
    private const string Bench = "zz:bench";

    private sealed class PlannerRig
    {
        public World World { get; }
        public EffectPlanner Planner { get; }
        public RecipeRegistry Recipes { get; } = new();
        public ItemRegistry Items { get; } = new();
        public ushort Head { get; }
        public ushort Log { get; }
        public ushort Plank { get; }

        public PlannerRig()
        {
            var blocks = new BlockRegistry();
            blocks.Register(new BlockDefinition("zz:solid", true, Gray));
            Head = blocks.Register(new BlockDefinition("zz:head", true, Gray));
            World = new World(blocks);
            World.AddChunk(new Chunk(new ChunkPos(0, 0)));
            Log = Items.Register(new ItemDefinition("zz:log", null));
            Plank = Items.Register(new ItemDefinition("zz:plank", null));
            Planner = new EffectPlanner(World, Items, Recipes);
        }
    }

    [Fact]
    public void Craft_ZeroCountIngredient_PlansNoZeroDeltaEdit()
    {
        // 旧: 材料の個数 0 の行は 0 の持ち物編集を残さない。
        // 現在: 登録時に拒否されるため、プランナーには 0 個の材料が届かない。
        var rig = new PlannerRig();
        var ex = Assert.Throws<InvalidOperationException>(() => rig.Recipes.Register(new RecipeDefinition("zz:r0", Bench,
            new[] { new RecipeIngredient(rig.Log, 0) }, new RecipeIngredient(rig.Plank, 1))));
        Assert.Contains("zz:r0", ex.Message);
    }

    [Fact]
    public void Craft_ZeroCountResult_PlansNoZeroDeltaEdit()
    {
        // 旧: 完成品の個数 0 は 0 の付与編集を残さない。
        // 現在: 登録時に拒否されるため、プランナーには 0 個の完成品が届かない。
        var rig = new PlannerRig();
        var ex = Assert.Throws<InvalidOperationException>(() => rig.Recipes.Register(new RecipeDefinition("zz:rr0", Bench,
            new[] { new RecipeIngredient(rig.Log, 1) }, new RecipeIngredient(rig.Plank, 0))));
        Assert.Contains("zz:rr0", ex.Message);
    }

    [Fact]
    public void Engine_CraftWithZeroCountIngredient_TickDoesNotThrow()
    {
        // 旧: 材料の個数 0 のレシピで Tick が例外を投げない。
        // 現在: 登録時に拒否されるため、エンジンまで 0 個の材料は届かない。
        var items = new ItemRegistry();
        var log = items.Register(new ItemDefinition("zz:log", null));
        var plank = items.Register(new ItemDefinition("zz:plank", null));
        var recipes = new RecipeRegistry();
        var ex = Assert.Throws<InvalidOperationException>(() => recipes.Register(new RecipeDefinition("zz:r0", Bench,
            new[] { new RecipeIngredient(log, 0) }, new RecipeIngredient(plank, 1))));
        Assert.Contains("zz:r0", ex.Message);
    }

    [Fact]
    public void Engine_CraftWithZeroCountResult_TickDoesNotThrow()
    {
        // 旧: 完成品の個数 0 のレシピで Tick が例外を投げない。
        // 現在: 登録時に拒否されるため、エンジンまで 0 個の完成品は届かない。
        var items = new ItemRegistry();
        var log = items.Register(new ItemDefinition("zz:log", null));
        var plank = items.Register(new ItemDefinition("zz:plank", null));
        var recipes = new RecipeRegistry();
        var ex = Assert.Throws<InvalidOperationException>(() => recipes.Register(new RecipeDefinition("zz:rr0", Bench,
            new[] { new RecipeIngredient(log, 1) }, new RecipeIngredient(plank, 0))));
        Assert.Contains("zz:rr0", ex.Message);
    }

    private static BehaviorDefinition CraftBench() => new("zz:craft", "idle", new Dictionary<string, StateDefinition>
    {
        ["idle"] = new(null, null, new[] { new Transition(new PlayerInteractCondition(), "made") }),
        ["made"] = new(null, null, Array.Empty<Transition>()) { OnEnter = new StateEffect[] { new CraftEffect(Bench) } },
    }) { Interact = true };
}
