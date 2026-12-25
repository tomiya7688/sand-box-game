using SandBox.Core;

namespace Core.Tests;

/// <summary>実 mods/base の小麦（種 → 成長 3 段階 → 収穫）を、実データのまま読んで確かめる。</summary>
public class BaseWheatCropTests
{
    private static string RealModsRoot()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null && !File.Exists(Path.Combine(dir.FullName, "project.godot"))) dir = dir.Parent;
        Assert.NotNull(dir);
        return Path.Combine(dir!.FullName, "mods");
    }

    private static readonly string[] Stages =
    {
        "base:wheat_seed_stage_1", "base:wheat_seed_stage_2", "base:wheat_seed_stage_3",
    };

    [Fact]
    public void WheatStages_LoadFromRealModsWithoutWarnings()
    {
        var report = new LoadReport();
        var blocks = new BlockRegistry();
        var items = new ItemRegistry();
        var behaviors = new BehaviorRegistry();
        new ModLoader(blocks, items, report, behaviors, new AnimationRegistry()).LoadMods(RealModsRoot());

        Assert.Empty(report.Warnings);
        foreach (var id in Stages)
        {
            Assert.True(blocks.TryIdOf(id, out _), $"ブロックがありません: {id}");
            Assert.True(behaviors.TryGet(id, out _), $"振る舞いがありません: {id}");
        }
        Assert.True(items.TryIdOf("base:wheat", out _));
        Assert.True(items.TryIdOf("base:wheat_seed_item", out _));
    }

    [Fact]
    public void WheatStages_GrowInOrderAndHarvestGivesWheat()
    {
        var report = new LoadReport();
        var behaviors = new BehaviorRegistry();
        new ModLoader(new BlockRegistry(), new ItemRegistry(), report, behaviors, new AnimationRegistry()).LoadMods(RealModsRoot());

        // 段階 1・2 は timer で次の段階へ置き換える
        for (var i = 0; i < 2; i++)
        {
            var def = behaviors.Get(Stages[i]);
            var grown = def.States["grown"];
            Assert.Equal(new TimerCondition(60), def.States["growing"].Transitions[0].When);
            var replace = Assert.IsType<ReplaceEffect>(Assert.Single(grown.OnEnter));
            Assert.Equal(Stages[i + 1], replace.Block);
        }

        // 段階 3 は、プレイヤーが触ると小麦を 1 つ渡し、段階 1 に戻る
        var ripe = behaviors.Get(Stages[2]);
        Assert.Equal(new PlayerInteractCondition(), ripe.States["ripe"].Transitions[0].When);
        var harvested = ripe.States["harvested"].OnEnter;
        Assert.Equal(2, harvested.Count);
        Assert.Equal(new GiveEffect("base:wheat", 1), harvested[0]);
        Assert.Equal(new ReplaceEffect("base:wheat_seed_stage_1"), harvested[1]);
    }
}
