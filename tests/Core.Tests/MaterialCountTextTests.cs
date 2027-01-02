using SandBox.Core;
using Xunit;

namespace Core.Tests;

public class MaterialCountTextTests
{
    private static MaterialCountResult Ok(int total, params MaterialEntry[] entries) =>
        new(MaterialReason.Ok, "", new StructureSize(5, 4, 6), total, entries);

    [Fact]
    public void Format_FourOrFewerKinds_ListsAllWithoutBasePrefix()
    {
        var r = Ok(74,
            new MaterialEntry("base:stone", 40),
            new MaterialEntry("base:planks", 22),
            new MaterialEntry("base:glass", 8),
            new MaterialEntry("base:brick", 2));

        Assert.Equal("材料 幅5×高4×奥6・合計 74 個: stone 40, planks 22, glass 8, brick 2",
            MaterialCountText.Format(r));
    }

    [Fact]
    public void Format_MoreThanFourKinds_ShowsTopFourAndRestAsCount()
    {
        var r = Ok(74,
            new MaterialEntry("base:stone", 40),
            new MaterialEntry("base:planks", 22),
            new MaterialEntry("base:glass", 8),
            new MaterialEntry("base:brick", 2),
            new MaterialEntry("base:dirt", 1),
            new MaterialEntry("base:gravel", 1));

        Assert.Equal("材料 幅5×高4×奥6・合計 74 個: stone 40, planks 22, glass 8, brick 2, 他 2 種 2 個",
            MaterialCountText.Format(r));
    }

    [Fact]
    public void Format_EmptyBox_ShowsZeroTotalWithoutList()
    {
        var r = Ok(0);

        Assert.Equal("材料 幅5×高4×奥6・合計 0 個", MaterialCountText.Format(r));
    }

    [Fact]
    public void Format_FailedCount_ShowsMessageOnly()
    {
        var r = new MaterialCountResult(MaterialReason.TooLarge, "範囲が大きすぎます（100 セル。上限は 50 セル）",
            default, 0, Array.Empty<MaterialEntry>());

        Assert.Equal("材料: 範囲が大きすぎます（100 セル。上限は 50 セル）", MaterialCountText.Format(r));
    }

    [Fact]
    public void Format_OtherNamespaces_KeepTheirFullId()
    {
        var r = Ok(3, new MaterialEntry("mymod:ruby", 2), new MaterialEntry("base:stone", 1));

        Assert.Equal("材料 幅5×高4×奥6・合計 3 個: mymod:ruby 2, stone 1", MaterialCountText.Format(r));
    }

    [Fact]
    public void Format_ChunkNotLoaded_SaysUnloadedAndShowsNoNumbers()
    {
        // 欠けた数を正しい数として見せない（#51 (b)）。数は出さず「未読み込みあり」と理由を出す
        var r = new MaterialCountResult(MaterialReason.ChunkNotLoaded, "範囲内のチャンク (1, 0) が読み込まれていません",
            default, 0, Array.Empty<MaterialEntry>());

        Assert.Equal("材料: 未読み込みあり（範囲内のチャンク (1, 0) が読み込まれていません）", MaterialCountText.Format(r));
    }
}
