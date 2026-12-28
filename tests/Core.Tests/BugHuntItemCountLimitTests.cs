using SandBox.Core;
using Xunit;

namespace Core.Tests;

// バグ探し: 持ち物の個数が上限（EffectLimits.MaxItemCount = 9999）付近にあるときの give / take / craft。
// 期待: 上限で止めて（capped）計画自体を失敗させる（refused）か、黙って溢れたり負になったりしない。
// ID はこのテスト専用の架空のもの。
public class BugHuntItemCountLimitTests
{
    private const string Item = "zz:limit_item";
    private const string Log = "zz:limit_log";
    private const string Plank = "zz:limit_plank";
    private const string Bench = "zz:limit_bench";
    private static readonly WorldPos P = new(4, 10, 4);

    private static PlayerState ActorWith(params (string Item, int Count)[] items)
    {
        var player = new PlayerState(P, statDefs: StatTestSupport.Base);
        foreach (var (item, count) in items) if (count > 0) player.Add(item, count);
        return player;
    }

    // BehaviorEngine.ApplyPlan の持ち物部分と同じ適用
    private static void ApplyItems(PlayerState actor, IReadOnlyList<PlannedEdit> plan)
    {
        foreach (var edit in plan)
        {
            if (edit is not ItemEdit item) continue;
            if (item.Delta > 0) actor.Add(item.Item, item.Delta);
            else actor.TryTake(item.Item, -item.Delta);
        }
    }

    private static EffectPlanner NewPlanner(RecipeRegistry? recipes = null, ItemRegistry? items = null)
    {
        var blocks = new BlockRegistry();
        blocks.Register(new BlockDefinition("zz:solid", true, new Color32(1, 2, 3)));
        var world = new World(blocks);
        world.AddChunk(new Chunk(new ChunkPos(0, 0)));
        return new EffectPlanner(world, items, recipes);
    }

    [Fact]
    public void Give_OneToCountAtLimit_IsCappedOrRefused()
    {
        var planner = NewPlanner();
        var actor = ActorWith((Item, EffectLimits.MaxItemCount));

        var plan = planner.TryPlan(P, new StateEffect[] { new GiveEffect(Item, 1) }, actor);

        // 上限で止める（計画が失敗）か、9999 のまま。10000 に溢れてはいけない
        if (plan is not null) ApplyItems(actor, plan);
        Assert.True(plan is null || actor.Count(Item) == EffectLimits.MaxItemCount,
            $"9999 個の持ち物に 1 を付与したら {actor.Count(Item)} になった（上限 9999 を超えた）");
        Assert.InRange(actor.Count(Item), 0, EffectLimits.MaxItemCount);
    }

    [Fact]
    public void Craft_ResultWouldExceedLimit_IsCappedOrRefused()
    {
        var items = new ItemRegistry();
        var logId = items.Register(new ItemDefinition(Log, null));
        var plankId = items.Register(new ItemDefinition(Plank, null));
        var recipes = new RecipeRegistry();
        // 丸太 1 → 板 4（作業台）
        recipes.Register(new RecipeDefinition("zz:limit_planks", Bench,
            new[] { new RecipeIngredient(logId, 1) }, new RecipeIngredient(plankId, 4)));
        var planner = NewPlanner(recipes, items);
        var actor = ActorWith((Log, 1), (Plank, EffectLimits.MaxItemCount));

        var plan = planner.TryPlan(P, new StateEffect[] { new CraftEffect(Bench) }, actor);

        if (plan is not null) ApplyItems(actor, plan);
        Assert.True(plan is null || actor.Count(Plank) == EffectLimits.MaxItemCount,
            $"板 9999 個の所持で作業台の完成品 4 個を作ったら板が {actor.Count(Plank)} になった（上限 9999 を超えた）");
        Assert.InRange(actor.Count(Plank), 0, EffectLimits.MaxItemCount);
    }
}
