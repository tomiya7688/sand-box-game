using SandBox.Core;
using Xunit;

namespace Core.Tests;

// 満腹（空腹 20）では食べられない、を実の mods/base の行動定義で確かめる（player-survival-numbers §2）。
public class BaseFoodEatWhenNotFullTests
{
    private static string RealModsRoot()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null && !File.Exists(Path.Combine(dir.FullName, "project.godot"))) dir = dir.Parent;
        Assert.NotNull(dir);
        return Path.Combine(dir!.FullName, "mods");
    }

    public static IEnumerable<object[]> FoodIds() => new[]
    {
        new object[] { "base:wheat" },
        new object[] { "base:raw_meat" },
        new object[] { "base:raw_fish" },
        new object[] { "base:cooked_meat" },
        new object[] { "base:cooked_fish" },
        new object[] { "base:cooked_dish" },
        new object[] { "base:bread" },
    };

    // 食べ物 1 個を持つ操作者が右クリックし、1 ティック進めた結果を返す。
    private static (string State, int Held, int Hunger) Eat(BehaviorDefinition def, int hunger)
    {
        var registry = new BlockRegistry();
        var world = new World(registry);
        world.AddChunk(new Chunk(new ChunkPos(0, 0)));
        var block = registry.Register(new BlockDefinition(def.Id + "_block", true, new Color32(128, 128, 128), def.Id));
        var active = new ActiveBehaviorSet();
        var engine = new BehaviorEngine(world, new Dictionary<ushort, BehaviorDefinition> { [block] = def }, active, seed: 0);
        var pos = new WorldPos(5, 5, 5);
        world.SetBlock(pos, block);
        active.Add(pos);

        var player = new PlayerState(new WorldPos(0, 0, 0), statDefs: StatTestSupport.Base, savedStats: new Dictionary<string, int> { ["hunger"] = hunger });
        player.Add(def.Id, 1);
        engine.Interact(pos, player);
        engine.Tick();
        return (engine.CurrentStateName(pos)!, player.Count(def.Id), player.Stat("hunger"));
    }

    [Theory]
    [MemberData(nameof(FoodIds))]
    public void Food_IsNotEatenAtFullHunger(string id)
    {
        var report = new LoadReport();
        var behaviors = new BehaviorRegistry();
        new ModLoader(new BlockRegistry(), new ItemRegistry(), report, behaviors, new AnimationRegistry()).LoadMods(RealModsRoot());
        Assert.Empty(report.Warnings);
        Assert.True(behaviors.TryGet(id, out var def), $"{id} の行動定義が登録されていません");

        // 対照: 空腹 19 なら食べられる（この検査が何でも拒む誤りでないことを示す）
        var hungry = Eat(def!, hunger: 19);
        Assert.Equal("eaten", hungry.State);
        Assert.Equal(0, hungry.Held);

        var full = Eat(def!, hunger: 20);
        Assert.Equal("idle", full.State);
        Assert.Equal(1, full.Held);
        Assert.Equal(20, full.Hunger);
    }
}
