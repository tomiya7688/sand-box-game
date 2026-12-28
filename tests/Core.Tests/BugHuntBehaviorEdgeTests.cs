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
        // 材料の個数 0 の行は、0 の持ち物編集を残さない（#466 の take / give と同じ扱い）
        var rig = new PlannerRig();
        rig.Recipes.Register(new RecipeDefinition("zz:r0", Bench,
            new[] { new RecipeIngredient(rig.Log, 0) }, new RecipeIngredient(rig.Plank, 1)));
        var actor = new PlayerState(P);

        var plan = rig.Planner.TryPlan(P, new StateEffect[] { new CraftEffect(Bench) }, actor);

        if (plan is not null)
            Assert.DoesNotContain(plan, e => e is ItemEdit { Delta: 0 });
    }

    [Fact]
    public void Craft_ZeroCountResult_PlansNoZeroDeltaEdit()
    {
        // 完成品の個数 0 も、0 の付与編集を残さない
        var rig = new PlannerRig();
        rig.Recipes.Register(new RecipeDefinition("zz:rr0", Bench,
            new[] { new RecipeIngredient(rig.Log, 1) }, new RecipeIngredient(rig.Plank, 0)));
        var actor = new PlayerState(P);
        actor.Add(rig.Items.Get(rig.Log).Name, 1);

        var plan = rig.Planner.TryPlan(P, new StateEffect[] { new CraftEffect(Bench) }, actor);

        if (plan is not null)
            Assert.DoesNotContain(plan, e => e is ItemEdit { Delta: 0 });
    }

    [Fact]
    public void Engine_CraftWithZeroCountIngredient_TickDoesNotThrow()
    {
        var blocks = new BlockRegistry();
        var items = new ItemRegistry();
        var log = items.Register(new ItemDefinition("zz:log", null));
        var plank = items.Register(new ItemDefinition("zz:plank", null));
        var recipes = new RecipeRegistry();
        recipes.Register(new RecipeDefinition("zz:r0", Bench,
            new[] { new RecipeIngredient(log, 0) }, new RecipeIngredient(plank, 1)));

        var world = new World(blocks);
        world.AddChunk(new Chunk(new ChunkPos(0, 0)));
        var def = CraftBench();
        var id = blocks.Register(new BlockDefinition("zz:bench_block", true, Gray, def.Id));
        var active = new ActiveBehaviorSet();
        var engine = new BehaviorEngine(world, new Dictionary<ushort, BehaviorDefinition> { [id] = def },
            active, seed: 0, items, recipes);
        world.SetBlock(P, id);
        active.Add(P);

        engine.Interact(P, new PlayerState(P));
        var ex = Record.Exception(() => engine.Tick());

        Assert.Null(ex);
    }

    [Fact]
    public void Engine_CraftWithZeroCountResult_TickDoesNotThrow()
    {
        var blocks = new BlockRegistry();
        var items = new ItemRegistry();
        var log = items.Register(new ItemDefinition("zz:log", null));
        var plank = items.Register(new ItemDefinition("zz:plank", null));
        var recipes = new RecipeRegistry();
        recipes.Register(new RecipeDefinition("zz:rr0", Bench,
            new[] { new RecipeIngredient(log, 1) }, new RecipeIngredient(plank, 0)));

        var world = new World(blocks);
        world.AddChunk(new Chunk(new ChunkPos(0, 0)));
        var def = CraftBench();
        var id = blocks.Register(new BlockDefinition("zz:bench_block", true, Gray, def.Id));
        var active = new ActiveBehaviorSet();
        var engine = new BehaviorEngine(world, new Dictionary<ushort, BehaviorDefinition> { [id] = def },
            active, seed: 0, items, recipes);
        world.SetBlock(P, id);
        active.Add(P);

        var actor = new PlayerState(P);
        actor.Add("zz:log", 1);
        engine.Interact(P, actor);
        var ex = Record.Exception(() => engine.Tick());

        Assert.Null(ex);
    }

    private static BehaviorDefinition CraftBench() => new("zz:craft", "idle", new Dictionary<string, StateDefinition>
    {
        ["idle"] = new(null, null, new[] { new Transition(new PlayerInteractCondition(), "made") }),
        ["made"] = new(null, null, Array.Empty<Transition>()) { OnEnter = new StateEffect[] { new CraftEffect(Bench) } },
    }) { Interact = true };
}
