using SandBox.Core;
using Xunit;

namespace Core.Tests;

// 条件 stat_below: {"stat_below": {"hunger": N}} は、操作者の stat が N より小さいとき真。ブロック ID はこのテスト専用の架空のもの。
public class StatBelowConditionTests
{
    private static readonly WorldPos P = new(4, 10, 4);

    // idle -(when)-> done -(timer 1)-> idle。when は右クリックと stat_below を組み合わせる。
    private static string Machine(string when) =>
        "{\"id\":\"zz:m\",\"initial\":\"idle\",\"states\":{"
        + "\"idle\":{\"transitions\":[{\"when\":" + when + ",\"to\":\"done\"}]},"
        + "\"done\":{\"transitions\":[{\"when\":{\"timer\":1},\"to\":\"idle\"}]}}}";

    private const string HungerBelow20 =
        "{\"all\":[{\"player_interact\":true},{\"stat_below\":{\"hunger\":20}}]}";

    private static string Run(int hunger)
    {
        var def = BehaviorJson.Parse(Machine(HungerBelow20), out var error);
        Assert.True(def is not null, error);

        var registry = new BlockRegistry();
        var world = new World(registry);
        world.AddChunk(new Chunk(new ChunkPos(0, 0)));
        var machine = registry.Register(new BlockDefinition("zz:machine", true, new Color32(1, 2, 3), "zz:m"));
        var active = new ActiveBehaviorSet();
        var engine = new BehaviorEngine(world, new Dictionary<ushort, BehaviorDefinition> { [machine] = def! }, active, seed: 0);
        world.SetBlock(P, machine);
        active.Add(P);

        var player = new PlayerState(new WorldPos(0, 0, 0), statDefs: StatTestSupport.Base, savedStats: new Dictionary<string, int> { ["hunger"] = hunger });
        engine.Interact(P, player);
        engine.Tick();
        return engine.CurrentStateName(P)!;
    }

    [Fact]
    public void StatBelow_IsTrueWhenHungerIsBelowValue()
    {
        Assert.Equal("done", Run(19));
    }

    [Fact]
    public void StatBelow_IsFalseWhenHungerEqualsValue()
    {
        Assert.Equal("idle", Run(20));
    }

    // 存在しない stat は、数値の定義を全部読んだ後で ModLoader が照合し、その行動を読み飛ばす（警告に stat 名を出す）。
    [Fact]
    public void StatBelow_UnknownStat_IsSkippedByLoaderWithStatNameInWarning()
    {
        var tmp = Path.Combine(Path.GetTempPath(), "stat-below-" + Guid.NewGuid().ToString("N"));
        var dir = Path.Combine(tmp, "zz", "behaviors");
        Directory.CreateDirectory(dir);
        File.WriteAllText(Path.Combine(dir, "m.json"), Machine("{\"stat_below\":{\"stamina\":20}}"));
        try
        {
            var report = new LoadReport();
            var behaviors = new BehaviorRegistry();
            new ModLoader(new BlockRegistry(), new ItemRegistry(), report, behaviors, new AnimationRegistry()).LoadMods(tmp);

            Assert.False(behaviors.TryGet("zz:m", out _));
            Assert.Contains(report.Warnings, w => w.Contains("stamina"));
        }
        finally
        {
            Directory.Delete(tmp, recursive: true);
        }
    }
}
