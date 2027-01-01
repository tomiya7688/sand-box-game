using SandBox.Core;
using Xunit;

namespace Core.Tests;

/// <summary>実の mods/base から読み込んだチェスト（base:chest）が、容器・作業台のレシピ・置けるアイテムとして揃っていること（#69）。</summary>
public class ChestModTests
{
    private static string RealModsRoot()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null && !File.Exists(Path.Combine(dir.FullName, "project.godot"))) dir = dir.Parent;
        Assert.NotNull(dir);
        return Path.Combine(dir!.FullName, "mods");
    }

    [Fact]
    public void Chest_IsAContainer_WithCapacity_FromModJson()
    {
        var report = new LoadReport();
        var blocks = new BlockRegistry();
        var behaviors = new BehaviorRegistry();
        new ModLoader(blocks, new ItemRegistry(), report, behaviors, new AnimationRegistry()).LoadMods(RealModsRoot());

        Assert.True(behaviors.TryGet("base:chest", out var def));
        Assert.Equal(1728, def!.ContainerCapacity);
        Assert.DoesNotContain(report.Warnings, w => w.Contains("chest"));
    }

    [Fact]
    public void ChestItem_PlacesChest_AndChestRecipeUsesWorkbench()
    {
        var report = new LoadReport();
        var blocks = new BlockRegistry();
        var items = new ItemRegistry();
        var recipes = new RecipeRegistry();
        new ModLoader(blocks, items, report, new BehaviorRegistry(), new AnimationRegistry(),
            new StructureLibrary(), new BiomeRegistry(), recipes).LoadMods(RealModsRoot());

        Assert.True(items.TryIdOf("base:chest_item", out var itemId));
        var placed = items.Get(itemId).PlacesBlock;
        Assert.NotNull(placed);
        Assert.Equal("base:chest", blocks.Get(placed!.Value).Name);
        Assert.True(recipes.TryGet("base:chest", out var recipe));
        Assert.Equal("base:workbench", recipe!.Station);
        Assert.DoesNotContain(report.Warnings, w => w.Contains("chest"));
    }
}
