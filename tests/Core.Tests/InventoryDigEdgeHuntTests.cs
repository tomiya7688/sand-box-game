using SandBox.Core;
using Xunit;

namespace Core.Tests;

// バグ探し用。持ち物（ItemCount / PlayerState）と、掘削・ドロップ相当の作用（EffectPlanner の take / give / push / retract）の境界入力を確かめる。
// 既存の InventoryEdgeHuntTests / InventoryMechanismTests / EffectPlannerTests / PlayerInventoryTests と重ならない入力だけを置く。
// 期待と違うものは FAIL-finding（失敗のまま残す。修正はしない）。
public class InventoryDigEdgeHuntTests
{
    private const string Stone = "zz:stone_item";
    private const string Dirt = "zz:dirt_item";
    private const string Wood = "zz:wood_item";
    private static readonly WorldPos P = new(4, 10, 4);

    // ---- ItemCount（スタック上限）----

    // PASS-confirmed 期待: 上限ちょうどまで入り、そのあと 1 つも入らず 1 が溢れて返る。
    [Fact]
    public void ItemCount_FullStack_AddOneReturnsOneAndCountStaysAtLimit()
    {
        var c = new ItemCount(1, 64);

        Assert.Equal(0, c.Add(64));
        Assert.Equal(1, c.Add(1));
        Assert.Equal(64, c.Count);
    }

    // PASS-confirmed 期待: 上限ちょうどの追加は溢れを残さず、その個数をそのまま取り出せる。
    [Fact]
    public void ItemCount_ExactMaxStack_FitsWithNoOverflowAndTakesAllBack()
    {
        var c = new ItemCount(1, 64);

        var overflow = c.Add(64);

        Assert.Equal(0, overflow);
        Assert.Equal(64, c.Count);
        Assert.True(c.Take(64));
        Assert.Equal(0, c.Count);
    }

    // PASS-confirmed 期待: 9 入るところに 9 を足すと 2 だけ溢れる（上限 10 で止まる）。
    [Fact]
    public void ItemCount_PartialOverflow_ReturnsOnlyTheUnfittedRemainder()
    {
        var c = new ItemCount(1, 10);
        c.Add(3);

        var overflow = c.Add(9);

        Assert.Equal(2, overflow);
        Assert.Equal(10, c.Count);
    }

    // PASS-confirmed 期待: 上限 1 のスタックに 2 を入れると 1 だけ入り、溢れ 1 が返る。
    [Fact]
    public void ItemCount_StackLimitOne_AddTwoReturnsOne()
    {
        var c = new ItemCount(1, 1);

        Assert.Equal(1, c.Add(2));
        Assert.Equal(1, c.Count);
    }

    // PASS-confirmed 期待: 持っている数より多く取り出すと false で、個数は変わらない。
    [Fact]
    public void ItemCount_TakeMoreThanPresent_ReturnsFalseAndKeepsCount()
    {
        var c = new ItemCount(1, 64);
        c.Add(5);

        Assert.False(c.Take(6));
        Assert.Equal(5, c.Count);
    }

    // PASS-confirmed 期待: 上限 0 以下のスタックは作れない。
    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    [InlineData(int.MinValue)]
    public void ItemCount_NonPositiveStackLimit_Throws(int limit)
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => new ItemCount(1, limit));
    }

    // PASS-confirmed 期待: 0 以下の個数の追加・取り出しは例外。
    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    [InlineData(int.MinValue)]
    public void ItemCount_NonPositiveAddOrTake_Throws(int amount)
    {
        var c = new ItemCount(1, 64);
        c.Add(3);

        Assert.Throws<ArgumentOutOfRangeException>(() => c.Add(amount));
        Assert.Throws<ArgumentOutOfRangeException>(() => c.Take(amount));
        Assert.Equal(3, c.Count);
    }

    // ---- PlayerState（持ち物の出し入れ）----

    // PASS-confirmed 期待: 持っている数より多く取り出すと false、個数もキーも残る。
    [Fact]
    public void PlayerState_TakeMoreThanPresent_KeepsCountAndKey()
    {
        var player = new PlayerState(P, statDefs: StatTestSupport.Base);
        player.Add(Stone, 2);

        Assert.False(player.TryTake(Stone, 3));
        Assert.Equal(2, player.Count(Stone));
        Assert.True(player.Inventory.ContainsKey(Stone));
    }

    // PASS-confirmed 期待: 持っている数ちょうどを取り出すと 0 になり、キーは消える（空の項目を残さない）。
    [Fact]
    public void PlayerState_TakeExactlyAll_RemovesKey()
    {
        var player = new PlayerState(P, statDefs: StatTestSupport.Base);
        player.Add(Stone, 7);

        Assert.True(player.TryTake(Stone, 7));
        Assert.False(player.Inventory.ContainsKey(Stone));
        Assert.Equal(0, player.Count(Stone));
    }

    // PASS-confirmed 期待: 0 以下の個数の追加・取り出しは例外で、個数は変わらない。
    [Theory]
    [InlineData(0)]
    [InlineData(-5)]
    public void PlayerState_NonPositiveAddOrTake_ThrowsAndChangesNothing(int amount)
    {
        var player = new PlayerState(P, statDefs: StatTestSupport.Base);
        player.Add(Stone, 4);

        Assert.Throws<ArgumentOutOfRangeException>(() => player.Add(Stone, amount));
        Assert.Throws<ArgumentOutOfRangeException>(() => player.TryTake(Stone, amount));
        Assert.Equal(4, player.Count(Stone));
    }

    // PASS-confirmed 期待: 読み込み時、個数 0 や負の項目は捨て、正の項目だけ残る。
    [Fact]
    public void PlayerState_ConstructorDropsZeroAndNegativeEntries()
    {
        var saved = new Dictionary<string, int> { [Stone] = 0, [Dirt] = -4, [Wood] = 2 };

        var player = new PlayerState(P, saved, statDefs: StatTestSupport.Base);

        Assert.Equal(new[] { Wood }, player.Inventory.Keys.ToArray());
        Assert.Equal(2, player.Count(Wood));
    }

    // PASS-confirmed 期待: 空の持ち物から取り出すのは false で、何も作られない（空から掘る・捨てる相当）。
    [Fact]
    public void PlayerState_TakeFromEmpty_ReturnsFalseAndCreatesNothing()
    {
        var player = new PlayerState(P, statDefs: StatTestSupport.Base);

        Assert.False(player.TryTake(Stone, 1));
        Assert.Empty(player.Inventory);
    }

    // ---- EffectPlanner（掘削・ドロップ相当の作用）----

    private sealed class Rig
    {
        public World World { get; }
        public EffectPlanner Planner { get; }
        public ushort Solid { get; }

        public Rig()
        {
            var registry = new BlockRegistry();
            Solid = registry.Register(new BlockDefinition("zz:solid", true, new Color32(1, 2, 3)));
            World = new World(registry);
            World.AddChunk(new Chunk(new ChunkPos(0, 0)));
            Planner = new EffectPlanner(World);
        }
    }

    private static PlayerState ActorWith(string item, int count)
    {
        var player = new PlayerState(P, statDefs: StatTestSupport.Base);
        if (count > 0) player.Add(item, count);
        return player;
    }

    // PASS-confirmed 期待: 持ち物が無いのに取り出す作用は計画が失敗（null）。
    [Fact]
    public void Planner_TakeFromEmptyActor_FailsPlan()
    {
        var r = new Rig();

        var plan = r.Planner.TryPlan(P, new StateEffect[] { new TakeEffect(Stone, 1) }, ActorWith(Stone, 0));

        Assert.Null(plan);
    }

    // PASS-confirmed 期待: 持っている数ちょうどを取り出す計画は成功し、負の差分 -5 の 1 編集になる。
    [Fact]
    public void Planner_TakeExactlyHeld_PlansRemovalOfAll()
    {
        var r = new Rig();

        var plan = r.Planner.TryPlan(P, new StateEffect[] { new TakeEffect(Stone, 5) }, ActorWith(Stone, 5));

        Assert.NotNull(plan);
        var edit = Assert.Single(plan!);
        Assert.Equal(new ItemEdit(Stone, -5), edit);
    }

    // PASS-confirmed 期待: 持っている数より多く取る計画は失敗（null）。
    [Fact]
    public void Planner_TakeMoreThanHeld_FailsPlan()
    {
        var r = new Rig();

        var plan = r.Planner.TryPlan(P, new StateEffect[] { new TakeEffect(Stone, 3) }, ActorWith(Stone, 2));

        Assert.Null(plan);
    }

    // PASS-confirmed 期待: TryPlan は持ち物を書き換えない（計画だけ）。
    [Fact]
    public void Planner_TryPlan_DoesNotMutateActor()
    {
        var r = new Rig();
        var actor = ActorWith(Stone, 5);

        _ = r.Planner.TryPlan(P, new StateEffect[] { new TakeEffect(Stone, 2) }, actor);

        Assert.Equal(5, actor.Count(Stone));
    }

    // PASS-confirmed 期待: 同じ計画の中で、取った後の個数を基準に次の取り出しを判定する（5 - 2 = 3、3 を取れる）。
    [Fact]
    public void Planner_TakeThenTakeWithinPlan_UsesRunningCount()
    {
        var r = new Rig();

        var plan = r.Planner.TryPlan(P,
            new StateEffect[] { new TakeEffect(Stone, 2), new TakeEffect(Stone, 3) },
            ActorWith(Stone, 5));

        Assert.NotNull(plan);
        Assert.Equal(2, plan!.Count);
    }

    // PASS-confirmed 期待: 同じ計画の中で、取った後の個数を超える取り出しは計画ごと失敗（5 - 2 = 3 < 4）。
    [Fact]
    public void Planner_TakeThenTakeBeyondRunningCount_FailsWholePlan()
    {
        var r = new Rig();

        var plan = r.Planner.TryPlan(P,
            new StateEffect[] { new TakeEffect(Stone, 2), new TakeEffect(Stone, 4) },
            ActorWith(Stone, 5));

        Assert.Null(plan);
    }

    // PASS-confirmed 期待: 持ち物が無くても、空気の場所からの退避（retract、clear 指定）は何もせず成功（空の計画）。
    [Fact]
    public void Planner_RetractClearFromAir_PlansNothing()
    {
        var r = new Rig();
        var effects = new StateEffect[] { new RetractEffect(NeighborDir.Front, "zz:solid", 0, 4) };

        var plan = r.Planner.TryPlan(P, effects);

        Assert.NotNull(plan);
        Assert.Empty(plan!);
    }

    // PASS-confirmed 期待: 空気の場所で clear を指定した退避は、その先（c2）の固体を引かない（c1 が空気なので何も消さず、引く対象も無い）。
    [Fact]
    public void Planner_RetractWithPullFromAir_DoesNotPullFarBlock()
    {
        var r = new Rig();
        // 向き North の Front は z- 方向。c1 = (4,10,3)（空気）、c2 = (4,10,2)（固体）
        r.World.SetBlock(new WorldPos(4, 10, 2), r.Solid);
        var effects = new StateEffect[] { new RetractEffect(NeighborDir.Front, "zz:solid", 1, 4) };

        var plan = r.Planner.TryPlan(P, effects);

        Assert.NotNull(plan);
        Assert.Empty(plan!);
    }

    // PASS-confirmed 期待: 空気へ押すと、押す列は空で、fill のブロックが c1 に 1 つ置かれる。
    [Fact]
    public void Planner_PushIntoAirWithFill_OnlyPlacesFill()
    {
        var r = new Rig();
        var effects = new StateEffect[] { new PushEffect(NeighborDir.Front, 3, "zz:solid", 4) };

        var plan = r.Planner.TryPlan(P, effects);

        Assert.NotNull(plan);
        var edit = Assert.Single(plan!);
        var place = Assert.IsType<PlaceEdit>(edit);
        Assert.Equal(new WorldPos(4, 10, 3), place.Pos);
        Assert.Equal(r.Solid, place.BlockId);
    }

    // FAIL-finding 期待: 負の個数の取り出し（take -2）は計画が失敗する（null）はず。
    // 実際: 持っていない（0）のに成功し、ItemEdit(+2) になる。ApplyPlan は Delta > 0 を Add するので、取り出しが追加に化ける。
    // エンジンの Validate は JSON 経由の 0 以下を弾くが、EffectPlanner.TryPlan は public で検査しない。
    [Fact]
    public void Planner_NegativeTakeCount_ShouldFailPlan()
    {
        var r = new Rig();

        var plan = r.Planner.TryPlan(P, new StateEffect[] { new TakeEffect(Stone, -2) }, ActorWith(Stone, 0));

        Assert.Null(plan);
    }

    // FAIL-finding 期待: 負の個数の付与（give -3）は計画が失敗する（null）はず。
    // 実際: 持っていない（0）のに成功し、ItemEdit(-3) になる。ApplyPlan は TryTake(3) を呼ぶが、足りないと黙って何もしない。
    [Fact]
    public void Planner_NegativeGiveCount_ShouldFailPlan()
    {
        var r = new Rig();

        var plan = r.Planner.TryPlan(P, new StateEffect[] { new GiveEffect(Stone, -3) }, ActorWith(Stone, 0));

        Assert.Null(plan);
    }

    // FAIL-finding 期待: 個数 0 の取り出しは計画に 0 の編集を残さないはず（0 件の作用として扱う、または失敗）。
    // 実際: ItemEdit(Stone, 0) が残る。ApplyPlan はこれを actor.TryTake(0) に渡し、PlayerState.TryTake(0) は ArgumentOutOfRangeException を投げる（本ファイルの Theory で確認済み）。
    // エンジンの Validate は 0 を弾くので、現状は JSON 経由では届かない。EffectPlanner 単体の入力としての境界。
    [Fact]
    public void Planner_ZeroTakeCount_ShouldNotPlanZeroDeltaEdit()
    {
        var r = new Rig();

        var plan = r.Planner.TryPlan(P, new StateEffect[] { new TakeEffect(Stone, 0) }, ActorWith(Stone, 5));

        if (plan is null) return; // 失敗として扱うのも許容する
        Assert.DoesNotContain(plan, e => e is ItemEdit { Delta: 0 });
    }
}
