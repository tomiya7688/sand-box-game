using SandBox.Core;

namespace Core.Tests;

// Issue #86: ハーフブロック base:slab の形（高さ 0.5・全面）と色、ブロックアイテムの配置先が
// 実の mods/base のデータどおりであることを確かめる。
public class SlabBlockRegressionTests
{
    private static string RealModsRoot()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null && !File.Exists(Path.Combine(dir.FullName, "project.godot"))) dir = dir.Parent;
        Assert.NotNull(dir);
        return Path.Combine(dir!.FullName, "mods");
    }

    private static (LoadReport report, BlockRegistry blocks, ItemRegistry items) Load()
    {
        var report = new LoadReport();
        var blocks = new BlockRegistry();
        var items = new ItemRegistry();
        new ModLoader(blocks, items, report, new BehaviorRegistry(), new AnimationRegistry(),
            new StructureLibrary(), new BiomeRegistry(), new RecipeRegistry()).LoadMods(RealModsRoot());
        return (report, blocks, items);
    }

    [Fact]
    public void Slab_IsRegistered_WithoutWarnings()
    {
        var (report, blocks, _) = Load();
        Assert.True(blocks.TryIdOf("base:slab", out _), "base:slab が登録されていません");
        Assert.DoesNotContain(report.Warnings, w => w.Contains("slab.json"));
    }

    [Fact]
    public void Slab_Shape_IsFullFootprintHalfHeight_LowerHalf()
    {
        var (_, blocks, _) = Load();
        Assert.True(blocks.TryIdOf("base:slab", out var id));

        var shape = blocks.Get(id).Shape;
        Assert.NotNull(shape);
        Assert.Equal("slab", shape!.Group);
        // 底面は 1×1 の全面、高さは 0 から 0.5 までの下半分
        Assert.Equal(new Vec3(0f, 0f, 0f), shape.Center.Min);
        Assert.Equal(new Vec3(1f, 0.5f, 1f), shape.Center.Max);
        // 追加の突起（arms）はなく、形は箱 1 つだけ
        Assert.Empty(shape.Arms);
    }

    [Fact]
    public void Slab_IsNotOpaque_AndHasStoneGreyColor()
    {
        var (_, blocks, _) = Load();
        Assert.True(blocks.TryIdOf("base:slab", out var id));

        var def = blocks.Get(id);
        Assert.False(def.IsOpaque);
        // mods/base/blocks/slab.json の color（石系の灰色、base:stone と同じ 128 の灰色）
        Assert.Equal(new Color32(128, 128, 128), def.Color);
    }

    [Fact]
    public void SlabItem_PlacesSlabBlock()
    {
        var (_, blocks, items) = Load();
        Assert.True(blocks.TryIdOf("base:slab", out var slab));
        Assert.True(items.TryIdOf("base:slab_item", out var item), "base:slab_item が登録されていません");
        Assert.Equal(slab, items.Get(item).PlacesBlock);
    }
}
