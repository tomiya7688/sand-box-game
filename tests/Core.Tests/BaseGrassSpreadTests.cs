using SandBox.Core;

namespace Core.Tests;

/// <summary>実 mods/base の土（草の広がり #475）を、実データのまま読んで確かめる。上が草の土は、60 tick 後に草になる。</summary>
public class BaseGrassSpreadTests
{
    private static string RealModsRoot()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null && !File.Exists(Path.Combine(dir.FullName, "project.godot"))) dir = dir.Parent;
        Assert.NotNull(dir);
        return Path.Combine(dir!.FullName, "mods");
    }

    [Fact]
    public void Dirt_LoadsFromRealModsWithoutWarnings_AndHasBehavior()
    {
        var report = new LoadReport();
        var blocks = new BlockRegistry();
        var behaviors = new BehaviorRegistry();
        new ModLoader(blocks, new ItemRegistry(), report, behaviors, new AnimationRegistry()).LoadMods(RealModsRoot());

        Assert.Empty(report.Warnings);
        Assert.True(blocks.TryIdOf("base:dirt", out _));
        Assert.True(behaviors.TryGet("base:dirt", out _), "base:dirt の振る舞いがありません");
    }

    [Fact]
    public void Dirt_UnderGrass_TurnsIntoGrassAfterTimer_AndRevertsWhenGrassIsGone()
    {
        var report = new LoadReport();
        var behaviors = new BehaviorRegistry();
        new ModLoader(new BlockRegistry(), new ItemRegistry(), report, behaviors, new AnimationRegistry()).LoadMods(RealModsRoot());

        var def = behaviors.Get("base:dirt");
        var grassAbove = new NeighborCondition(NeighborDir.Up, "base:grass", null);

        // 待機: 真上が草になったら成長を始める
        Assert.Equal("idle", def.Initial);
        var idle = def.States["idle"].Transitions;
        var toGrowing = Assert.Single(idle, t => t.When.Equals(grassAbove));
        Assert.Equal("growing", toGrowing.To);

        // 成長: 60 tick（小麦の 1 段階と同じ）経つと広がる。真上の草が無くなったら待機に戻る
        var growing = def.States["growing"].Transitions;
        Assert.Equal(2, growing.Count);
        Assert.Contains(growing, t => t.When.Equals(new NotCondition(grassAbove)) && t.To == "idle");
        Assert.Contains(growing, t => t.When.Equals(new TimerCondition(60)) && t.To == "spread");

        // 広がった状態: 自分を草に置き換える
        var spread = def.States["spread"];
        Assert.Empty(spread.Transitions);
        var replace = Assert.IsType<ReplaceEffect>(Assert.Single(spread.OnEnter));
        Assert.Equal("base:grass", replace.Block);
    }
}
