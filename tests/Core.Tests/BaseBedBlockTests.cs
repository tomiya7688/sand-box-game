using SandBox.Core;

namespace Core.Tests;

/// <summary>base:bed（ベッド）が、実の mods/base から読み込まれ、右クリックでリスポーン地点を設定する振る舞いを持つことを確かめる（#314）。</summary>
public class BaseBedBlockTests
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
    public void Bed_IsRegistered()
    {
        var (_, blocks, _) = Load();
        Assert.True(blocks.TryIdOf("base:bed", out _), "base:bed が登録されていません");
    }

    [Fact]
    public void Bed_BehaviorParses_AndSetsRespawnOneBlockAbove()
    {
        var (report, blocks, behaviors) = Load();

        var def = blocks.Get(blocks.IdOf("base:bed"));
        Assert.Equal("base:bed", def.Behavior);
        Assert.True(behaviors.TryGet("base:bed", out var behavior), "base:bed の振る舞いが読み込まれていません");
        Assert.Contains(behavior.States.Values, s => s.OnEnter.Contains(new SetRespawnEffect(1)));
    }
}
