using SandBox.Core;

namespace Core.Tests;

/// <summary>base:sapling（苗木）が、実の mods/base から読み込まれ、成長の振る舞いが警告なしで解釈されることを確かめる。</summary>
public class BaseSaplingBlockTests
{
    private static string RealModsRoot()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null && !File.Exists(Path.Combine(dir.FullName, "project.godot"))) dir = dir.Parent;
        Assert.NotNull(dir);
        return Path.Combine(dir!.FullName, "mods");
    }

    private static (LoadReport report, BlockRegistry blocks, BehaviorRegistry behaviors) Load()
    {
        var report = new LoadReport();
        var blocks = new BlockRegistry();
        var behaviors = new BehaviorRegistry();
        new ModLoader(blocks, new ItemRegistry(), report, behaviors, new AnimationRegistry()).LoadMods(RealModsRoot());
        return (report, blocks, behaviors);
    }

    [Fact]
    public void Sapling_IsRegisteredWithSaplingBehavior()
    {
        var (_, blocks, _) = Load();

        Assert.True(blocks.TryIdOf("base:sapling", out _), "base:sapling が登録されていません");
        var def = blocks.Get(blocks.IdOf("base:sapling"));
        Assert.Equal("base:sapling", def.Behavior);
        Assert.False(def.IsOpaque);
    }

    [Fact]
    public void Sapling_Behavior_ParsesWithStartingStateAndTrunkReplace()
    {
        var (report, _, behaviors) = Load();

        Assert.Empty(report.Warnings);
        Assert.True(behaviors.TryGet("base:sapling", out var sapling), "base:sapling の振る舞いが登録されていません");
        Assert.Equal("growing", sapling.Initial);
        Assert.True(sapling.States.ContainsKey("growing"));
        Assert.True(sapling.States.TryGetValue("trunk", out var trunk), "trunk 状態がありません");
        Assert.Contains(trunk.OnEnter, e => e is ReplaceEffect r && r.Block == "base:oak_log");
    }

    [Fact]
    public void Sapling_Growth_RequiresTimerGrassBelowAndChance()
    {
        var (_, _, behaviors) = Load();
        Assert.True(behaviors.TryGet("base:sapling", out var sapling));

        var transitions = sapling.States["growing"].Transitions;
        Assert.Single(transitions);
        var all = Assert.IsType<AllCondition>(transitions[0].When);
        Assert.Contains(all.Items, c => c is TimerCondition);
        Assert.Contains(all.Items, c => c is NeighborCondition n && n.Dir == NeighborDir.Down && n.Block == "base:grass");
        Assert.Contains(all.Items, c => c is ChanceCondition);
        Assert.Equal("trunk", transitions[0].To);
    }
}
