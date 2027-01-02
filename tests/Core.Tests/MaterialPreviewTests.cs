using SandBox.Core;
using Xunit;

namespace Core.Tests;

/// <summary>#51 (b)(c)(d): 範囲選択中の材料数の予告と、未読み込みの表示。数は欠けたまま出さない。</summary>
public class MaterialPreviewTests
{
    private static (World World, BlockRegistry Blocks) Setup(params (int cx, int cz)[] chunks)
    {
        var (blocks, behaviors, _) = StructureTestKit.LoadRealMods();
        var (world, _) = StructureTestKit.NewWorld(blocks, behaviors, chunks.Length == 0 ? new[] { (0, 0) } : chunks);
        return (world, blocks);
    }

    [Fact]
    public void Update_WithoutFirstCorner_ShowsNothing()
    {
        var (w, _) = Setup();
        var p = new MaterialPreview();
        Assert.Null(p.Update(w, null, new WorldPos(1, 5, 1)));
        Assert.Null(p.Line);
    }

    [Fact]
    public void Update_WithCornerAndAim_ShowsTheCountOfTheBoxBetweenThem()
    {
        var (w, b) = Setup();
        w.SetBlock(new WorldPos(2, 5, 2), b.IdOf("base:stone"));
        var p = new MaterialPreview();

        var line = p.Update(w, new WorldPos(1, 5, 1), new WorldPos(3, 5, 3));

        Assert.Equal("材料 幅3×高1×奥3・合計 1 個: stone 1", line);
    }

    [Fact]
    public void Update_SameAim_DoesNotRecount()
    {
        // 角が変わったときに 1 回だけ数える。同じ狙いが続く間は、計算済みの値を返す（毎フレームの走査を防ぐ）
        var (w, b) = Setup();
        var p = new MaterialPreview();
        var a = new WorldPos(1, 5, 1);
        var aim = new WorldPos(3, 5, 3);
        var first = p.Update(w, a, aim);

        w.SetBlock(new WorldPos(2, 5, 2), b.IdOf("base:stone"));
        var second = p.Update(w, a, aim);

        Assert.Equal(first, second);
    }

    [Fact]
    public void Update_NewAim_RecountsTheBox()
    {
        var (w, b) = Setup();
        w.SetBlock(new WorldPos(2, 5, 2), b.IdOf("base:stone"));
        var p = new MaterialPreview();
        p.Update(w, new WorldPos(1, 5, 1), new WorldPos(1, 5, 1));

        var line = p.Update(w, new WorldPos(1, 5, 1), new WorldPos(3, 5, 3));

        Assert.Equal("材料 幅3×高1×奥3・合計 1 個: stone 1", line);
    }

    [Fact]
    public void Update_WhenAimHitsNothing_KeepsTheLastLine()
    {
        var (w, _) = Setup();
        var p = new MaterialPreview();
        var first = p.Update(w, new WorldPos(1, 5, 1), new WorldPos(3, 5, 3));

        Assert.Equal(first, p.Update(w, new WorldPos(1, 5, 1), null));
    }

    [Fact]
    public void Reset_ClearsTheLine()
    {
        var (w, _) = Setup();
        var p = new MaterialPreview();
        p.Update(w, new WorldPos(1, 5, 1), new WorldPos(3, 5, 3));

        p.Reset();

        Assert.Null(p.Line);
        Assert.Null(p.Update(w, null, new WorldPos(3, 5, 3)));
    }

    [Fact]
    public void Update_WhenAChunkIsNotLoaded_SaysUnloadedAndShowsNoNumbers()
    {
        // 読み込み済みのチャンクは (0,0) だけ。箱は (1,0) のチャンクまで届くので、未読み込みと出し数は出さない
        var (w, _) = Setup((0, 0));
        var p = new MaterialPreview();

        var line = p.Update(w, new WorldPos(15, 5, 1), new WorldPos(17, 5, 3));

        Assert.StartsWith("材料: 未読み込みあり", line);
        Assert.DoesNotContain("合計", line);
    }

    [Fact]
    public void Update_WhenTooLarge_ShowsTheReasonWithoutNumbers()
    {
        var (w, _) = Setup();
        var p = new MaterialPreview();

        var line = p.Update(w, new WorldPos(0, 0, 0), new WorldPos(500, 200, 500));

        Assert.StartsWith("材料: 範囲が大きすぎます", line);
        Assert.DoesNotContain("合計", line);
    }
}
