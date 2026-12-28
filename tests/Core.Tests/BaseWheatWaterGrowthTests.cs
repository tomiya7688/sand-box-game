using SandBox.Core;

namespace Core.Tests;

/// <summary>
/// 実 mods/base の小麦は、隣（東西南北のいずれか）に水源（base:water）があるときだけ成長する（#313）。
/// 段階 1・2 の growing → grown 遷移は「60 tick 経過」かつ「水が隣にある」。
/// </summary>
public class BaseWheatWaterGrowthTests
{
    private static string RealModsRoot()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null && !File.Exists(Path.Combine(dir.FullName, "project.godot"))) dir = dir.Parent;
        Assert.NotNull(dir);
        return Path.Combine(dir!.FullName, "mods");
    }

    [Theory]
    [InlineData("base:wheat_seed_stage_1")]
    [InlineData("base:wheat_seed_stage_2")]
    public void GrowthTransition_RequiresTimerAndAdjacentWater(string id)
    {
        var report = new LoadReport();
        var behaviors = new BehaviorRegistry();
        new ModLoader(new BlockRegistry(), new ItemRegistry(), report, behaviors, new AnimationRegistry()).LoadMods(RealModsRoot());

        Assert.DoesNotContain(report.Warnings, w => w.Contains(id.Replace("base:", "") + ".json"));
        var when = behaviors.Get(id).States["growing"].Transitions[0].When;

        var all = Assert.IsType<AllCondition>(when);
        Assert.Equal(2, all.Items.Count);
        Assert.Equal(new TimerCondition(60), all.Items[0]);
        var any = Assert.IsType<AnyCondition>(all.Items[1]);
        Assert.Equal(new Condition[]
        {
            new NeighborCondition(NeighborDir.North, "base:water", null),
            new NeighborCondition(NeighborDir.East, "base:water", null),
            new NeighborCondition(NeighborDir.South, "base:water", null),
            new NeighborCondition(NeighborDir.West, "base:water", null),
        }, any.Items);
    }
}
