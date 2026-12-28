using SandBox.Core;

namespace Core.Tests;

/// <summary>実 mods/base の耕地・種（水の隣にあることが育つための必須条件）を、実データのまま読んで確かめる。</summary>
public class BaseFarmlandCropTests
{
    private static string RealModsRoot()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null && !File.Exists(Path.Combine(dir.FullName, "project.godot"))) dir = dir.Parent;
        Assert.NotNull(dir);
        return Path.Combine(dir!.FullName, "mods");
    }

    private static (BlockRegistry Blocks, BehaviorRegistry Behaviors, LoadReport Report) Load()
    {
        var report = new LoadReport();
        var blocks = new BlockRegistry();
        var behaviors = new BehaviorRegistry();
        new ModLoader(blocks, new ItemRegistry(), report, behaviors, new AnimationRegistry()).LoadMods(RealModsRoot());
        return (blocks, behaviors, report);
    }

    [Fact]
    public void FarmlandAndCrop_IdsExistInRealMods()
    {
        var (blocks, behaviors, report) = Load();

        Assert.Empty(report.Warnings);
        Assert.True(blocks.TryIdOf("base:farmland", out _));
        Assert.True(blocks.TryIdOf("base:wheat_seed_stage_1", out _));
        Assert.True(blocks.TryIdOf("base:wheat_seed_stage_2", out _));
        Assert.True(blocks.TryIdOf("base:wheat_seed_stage_3", out _));
        Assert.True(behaviors.TryGet("base:dirt", out _));
        Assert.True(behaviors.TryGet("base:wheat_seed_stage_1", out _));
        Assert.True(behaviors.TryGet("base:wheat_seed_stage_2", out _));
    }

    [Fact]
    public void Dirt_TillsToFarmlandOnPlayerInteract()
    {
        var (_, behaviors, _) = Load();
        var dirt = behaviors.Get("base:dirt");

        var tilling = Assert.Single(dirt.States["idle"].Transitions, t => t.When is PlayerInteractCondition);
        Assert.Equal("tilled", tilling.To);
        var replace = Assert.IsType<ReplaceEffect>(Assert.Single(dirt.States["tilled"].OnEnter));
        Assert.Equal("base:farmland", replace.Block);
    }

    [Fact]
    public void Seed_WitheredWithoutFarmlandBelow_AndGrowthRuleUnchanged()
    {
        var (_, behaviors, _) = Load();
        var seed = behaviors.Get("base:wheat_seed_stage_1");
        var growing = seed.States["growing"].Transitions;

        // 下が耕地でなければ枯れる（隣接条件）
        var wither = growing.Single(t => t.To == "withered");
        var not = Assert.IsType<NotCondition>(wither.When);
        Assert.Equal(new NeighborCondition(NeighborDir.Down, "base:farmland", null), not.Inner);
        Assert.Equal(new ReplaceEffect("base:air"), Assert.Single(seed.States["withered"].OnEnter));

        // 成長の遷移（timer 60 かつ水が隣）は変えていない
        var first = Assert.IsType<AllCondition>(growing[0].When);
        Assert.Equal(new TimerCondition(60), first.Items[0]);
        Assert.Equal("grown", growing[0].To);
    }
}
