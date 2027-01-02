using SandBox.Core;

namespace Core.Tests;

/// <summary>実 mods/base の土（草の広がり #475）を、実データのまま読んで確かめる。</summary>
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
    public void Dirt_UnderGrass_DoesNotTurnIntoGrass()
    {
        var behaviors = new BehaviorRegistry();
        new ModLoader(new BlockRegistry(), new ItemRegistry(), new LoadReport(), behaviors, new AnimationRegistry()).LoadMods(RealModsRoot());

        // 覆われた土は草にならない。草の広がりは草のランダムティック（#475。Issue475RandomTickTests）
        var def = behaviors.Get("base:dirt");
        Assert.Equal("tilled", Assert.Single(def.States["idle"].Transitions).To);
        Assert.DoesNotContain(def.States.Values.SelectMany(s => s.OnEnter), e => e is ReplaceEffect { Block: "base:grass" });
    }
}
