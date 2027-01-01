using SandBox.Core;
using Xunit;

namespace Core.Tests;

// Issue #85: base:ladder の形と色。登録と薄い板の厚み・高さは ModLoaderRealDataTests が確かめている。
// ここは、実 mod の JSON で決まる幅・向き・色を確かめる（見た目の桟や向きは Godot 側で、ここでは扱わない）。
public class Issue85LadderTests
{
    private static string RealModsRoot()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null && !File.Exists(Path.Combine(dir.FullName, "project.godot"))) dir = dir.Parent;
        Assert.NotNull(dir);
        return Path.Combine(dir!.FullName, "mods");
    }

    private static (LoadReport report, BlockRegistry blocks) Load()
    {
        var report = new LoadReport();
        var blocks = new BlockRegistry();
        new ModLoader(blocks, new ItemRegistry(), report, new BehaviorRegistry(), new AnimationRegistry(), new StructureLibrary()).LoadMods(RealModsRoot());
        return (report, blocks);
    }

    [Fact]
    public void Ladder_IsFullWidthAndFacesTheWall()
    {
        var (report, blocks) = Load();
        Assert.Empty(report.Warnings);

        Assert.True(blocks.TryIdOf("base:ladder", out var id));
        var shape = blocks.Get(id).Shape!;

        // 面の向きを持つ（壁の向きに合わせて回す）。
        Assert.True(shape.HasFacing);

        // 横幅は一マス全部（X は 0〜1）。薄いのは壁に付く軸だけ。
        Assert.Equal(0f, shape.Center.Min.X);
        Assert.Equal(1f, shape.Center.Max.X);
        Assert.Equal(0f, shape.Center.Min.Z);
        Assert.Equal(0.125f, shape.Center.Max.Z);
    }

    [Fact]
    public void Ladder_ColourIsWoodBrown()
    {
        var (_, blocks) = Load();
        Assert.True(blocks.TryIdOf("base:ladder", out var id));
        // mods/base/blocks/ladder.json の color。木の茶色（Issue の候補 [160,120,70] とは別で、mod の値を正とする）。
        Assert.Equal(new Color32(140, 102, 61), blocks.Get(id).Color);
    }
}
