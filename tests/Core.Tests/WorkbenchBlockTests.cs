using SandBox.Core;

namespace Core.Tests;

/// <summary>
/// 実の mods/base から作業台（base:workbench）が読み込まれ、行動が効果 craft（station: base:workbench）を
/// 状態 crafting の on_enter に持つことを確かめる。レシピと craft の実行は対象外。
/// </summary>
public class WorkbenchBlockTests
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
    public void Workbench_IsRegistered()
    {
        var (_, blocks, _) = Load();
        Assert.True(blocks.TryIdOf("base:workbench", out _), "base:workbench が登録されていません");
    }

    [Fact]
    public void Workbench_IsOpaque_WithFlatTextureAndBehaviorReference()
    {
        var (_, blocks, _) = Load();

        var def = blocks.Get(blocks.IdOf("base:workbench"));
        Assert.True(def.IsOpaque);
        Assert.Equal("blocks", def.Texture);
        Assert.Equal("base:workbench", def.Behavior);
    }

    [Fact]
    public void Workbench_Behavior_ParsesCraftEffectForWorkbenchStation()
    {
        var (report, _, behaviors) = Load();

        Assert.True(behaviors.TryGet("base:workbench", out var def), "行動 base:workbench が読み込まれていません");
        Assert.Equal("waiting", def.Initial);
        Assert.True(def.States.TryGetValue("crafting", out var crafting), "状態 crafting がありません");
        var craft = Assert.Single(crafting!.OnEnter.OfType<CraftEffect>());
        Assert.Equal("base:workbench", craft.Station);
        Assert.DoesNotContain(report.Warnings, w => w.Contains("workbench"));
    }
}
