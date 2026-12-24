using SandBox.Core;

namespace Core.Tests;

/// <summary>base:trapdoor（跳ね上げ戸）が実 mods/ から読み込まれ、薄い板の形とレバー信号による開閉の行動を持つことを確かめる。</summary>
public class TrapdoorBlockTests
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
        var items = new ItemRegistry();
        var behaviors = new BehaviorRegistry();
        var animations = new AnimationRegistry();
        new ModLoader(blocks, items, report, behaviors, animations).LoadMods(RealModsRoot());
        return (report, blocks, behaviors);
    }

    [Fact]
    public void Trapdoor_LoadsWithoutWarnings()
    {
        var (report, blocks, _) = Load();
        Assert.Empty(report.Warnings);
        Assert.True(blocks.TryIdOf("base:trapdoor", out _));
    }

    [Fact]
    public void Trapdoor_IsThinFlatPlateWithFacing()
    {
        var (_, blocks, _) = Load();
        var def = blocks.Get(blocks.IdOf("base:trapdoor"));
        Assert.NotNull(def.Shape);
        Assert.True(def.Shape!.HasFacing);
        Assert.Equal("trapdoor", def.Shape.Group);
        Assert.Equal(new Box(new Vec3(0, 0, 0), new Vec3(1, 0.25f, 1)), def.Shape.Center);
        Assert.Empty(def.Shape.Arms);
        Assert.False(def.IsOpaque);
        Assert.Equal("base:trapdoor", def.Behavior);
    }

    [Fact]
    public void Trapdoor_OpensOnSignalAndClosesWithoutIt()
    {
        var (_, _, behaviors) = Load();
        Assert.True(behaviors.TryGet("base:trapdoor", out var trapdoor));
        Assert.Equal("closed", trapdoor.Initial);
        Assert.Equal(new[] { "closed", "open" }, trapdoor.States.Keys.OrderBy(k => k, StringComparer.Ordinal).ToArray());

        var closed = Assert.Single(trapdoor.States["closed"].Transitions);
        Assert.Equal(new SignalAtLeastCondition(1), closed.When);
        Assert.Equal("open", closed.To);

        var open = Assert.Single(trapdoor.States["open"].Transitions);
        Assert.Equal(new NotCondition(new SignalAtLeastCondition(1)), open.When);
        Assert.Equal("closed", open.To);
    }

    [Fact]
    public void Trapdoor_OpenStateUsesOpenAnimation()
    {
        var (report, _, behaviors) = Load();
        Assert.Empty(report.Warnings);
        Assert.True(behaviors.TryGet("base:trapdoor", out var trapdoor));
        Assert.Equal("base:trapdoor_open", trapdoor.States["open"].Animation);
        Assert.Null(trapdoor.States["closed"].Animation);
    }
}
