using SandBox.Core;
using Xunit;

namespace Core.Tests;

/// <summary>
/// 課題 #310: 空腹は時間で減り、小麦を食べると回復する。実の mods/base/behaviors/wheat.json で確かめる。
/// 食べられる条件は stat_below hunger 20。食べると小麦 1 を消費して空腹を 3 回復する（上限 20）。
/// </summary>
public class BaseWheatHungerRegressionTests
{
    private static string RealModsRoot()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null && !File.Exists(Path.Combine(dir.FullName, "project.godot"))) dir = dir.Parent;
        Assert.NotNull(dir);
        return Path.Combine(dir!.FullName, "mods");
    }

    private static BehaviorDefinition LoadWheat()
    {
        var behaviors = new BehaviorRegistry();
        var report = new LoadReport();
        new ModLoader(new BlockRegistry(), new ItemRegistry(), report, behaviors, new AnimationRegistry()).LoadMods(RealModsRoot());
        Assert.Empty(report.Warnings);
        Assert.True(behaviors.TryGet("base:wheat", out var def), "base:wheat の行動定義が登録されていません");
        return def!;
    }

    // 小麦ブロックを置き、操作者が右クリックして 1 ティック進めた結果を返す。
    private static PlayerState Eat(BehaviorDefinition def, PlayerState player, out string state)
    {
        var registry = new BlockRegistry();
        var world = new World(registry);
        world.AddChunk(new Chunk(new ChunkPos(0, 0)));
        var block = registry.Register(new BlockDefinition("zz:wheat_block", true, new Color32(128, 128, 128), def.Id));
        var active = new ActiveBehaviorSet();
        var engine = new BehaviorEngine(world, new Dictionary<ushort, BehaviorDefinition> { [block] = def }, active, seed: 0);
        var pos = new WorldPos(5, 5, 5);
        world.SetBlock(pos, block);
        active.Add(pos);

        engine.Interact(pos, player);
        engine.Tick();
        state = engine.CurrentStateName(pos)!;
        return player;
    }

    [Fact]
    public void Wheat_AtHunger10_IsEaten_TakesOneWheatAndRestoresThree()
    {
        var def = LoadWheat();
        var player = new PlayerState(new WorldPos(0, 0, 0), hunger: 10);
        player.Add("base:wheat", 1);

        Eat(def, player, out var state);

        Assert.Equal("eaten", state);
        Assert.Equal(0, player.Count("base:wheat"));
        Assert.Equal(13, player.Hunger);
    }

    [Fact]
    public void Wheat_AtHunger19_RestoreClampsToTwenty()
    {
        var def = LoadWheat();
        var player = new PlayerState(new WorldPos(0, 0, 0), hunger: 19);
        player.Add("base:wheat", 1);

        Eat(def, player, out var state);

        Assert.Equal("eaten", state);
        Assert.Equal(20, player.Hunger);
    }

    [Fact]
    public void Wheat_AfterHungerDropsFromFullByTime_IsEatenAndRestoresThree()
    {
        var def = LoadWheat();
        var player = new PlayerState(new WorldPos(0, 0, 0));
        // 満腹 20 から 1200 ticks ごとに 1 下がり、6000 ticks で 15 になる。
        player.AdvanceHungerTicks(6000);
        Assert.Equal(15, player.Hunger);
        player.Add("base:wheat", 1);

        Eat(def, player, out var state);

        Assert.Equal("eaten", state);
        Assert.Equal(18, player.Hunger);
        Assert.Equal(0, player.Count("base:wheat"));
    }
}
