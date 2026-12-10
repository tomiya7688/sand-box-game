using SandBox.Core;

namespace Core.Tests;

/// <summary>リポジトリ直下の実 mods/ を読み、本体 mod のデータが警告なしで解決されることを確かめる。</summary>
public class ModLoaderRealDataTests
{
    private static string RealModsRoot()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null && !File.Exists(Path.Combine(dir.FullName, "project.godot"))) dir = dir.Parent;
        Assert.NotNull(dir);
        return Path.Combine(dir!.FullName, "mods");
    }

    private static (LoadReport report, BlockRegistry blocks, ItemRegistry items, BehaviorRegistry behaviors, AnimationRegistry animations) Load()
    {
        var report = new LoadReport();
        var blocks = new BlockRegistry();
        var items = new ItemRegistry();
        var behaviors = new BehaviorRegistry();
        var animations = new AnimationRegistry();
        new ModLoader(blocks, items, report, behaviors, animations).LoadMods(RealModsRoot());
        return (report, blocks, items, behaviors, animations);
    }

    [Fact]
    public void RealMods_LoadWithoutWarnings()
    {
        var (report, _, _, _, _) = Load();
        Assert.Empty(report.Warnings);
    }

    [Fact]
    public void RealMods_DoorIsReadAsStateMachine()
    {
        var (_, blocks, _, behaviors, _) = Load();
        Assert.True(behaviors.TryGet("base:door", out var door));
        Assert.Equal("closed", door.Initial);
        Assert.Equal(new[] { "closed", "closing", "open", "opening" }, door.States.Keys.OrderBy(k => k, StringComparer.Ordinal).ToArray());

        var closed = Assert.Single(door.States["closed"].Transitions);
        Assert.IsType<PlayerInteractCondition>(closed.When);
        Assert.Equal("opening", closed.To);
        Assert.Null(door.States["closed"].Animation);

        Assert.Equal("base:door_open", door.States["opening"].Animation);
        var opening = Assert.Single(door.States["opening"].Transitions);
        Assert.Equal(new TimerCondition(20), opening.When);
        Assert.Equal("open", opening.To);

        var open = Assert.Single(door.States["open"].Transitions);
        Assert.IsType<PlayerInteractCondition>(open.When);
        Assert.Equal("closing", open.To);

        Assert.Equal("base:door_close", door.States["closing"].Animation);
        var closing = Assert.Single(door.States["closing"].Transitions);
        Assert.Equal(new TimerCondition(20), closing.When);
        Assert.Equal("closed", closing.To);

        Assert.True(blocks.TryIdOf("base:door", out var id));
        Assert.Equal("base:door", blocks.Get(id).Behavior);
    }

    [Fact]
    public void RealMods_DoorOpenAnimationResolves()
    {
        var (_, _, _, _, animations) = Load();
        Assert.True(animations.TryGet("base:door_open", out var open));
        Assert.Equal(1.0f, open.Duration);
        Assert.False(open.Loop);
        Assert.Equal(2, open.Keyframes.Count);
        Assert.Equal(0f, open.Keyframes[0].Time);
        Assert.Equal(0f, open.Keyframes[0].Rotation.Y);
        Assert.Equal(1.0f, open.Keyframes[1].Time);
        Assert.Equal(90f, open.Keyframes[1].Rotation.Y);
        Assert.True(animations.TryGet("base:door_close", out _));
    }

    [Fact]
    public void RealMods_ProvideStoneGrassAndItems()
    {
        var (_, blocks, items, _, _) = Load();
        Assert.True(blocks.TryIdOf("base:stone", out var stone));
        Assert.True(blocks.TryIdOf("base:grass", out _));
        Assert.True(blocks.TryIdOf("base:door", out var door));
        Assert.True(items.TryIdOf("base:stone_item", out var si));
        Assert.Equal(stone, items.Get(si).PlacesBlock);
        Assert.True(items.TryIdOf("base:door_item", out var di));
        Assert.Equal(door, items.Get(di).PlacesBlock);
    }
}
