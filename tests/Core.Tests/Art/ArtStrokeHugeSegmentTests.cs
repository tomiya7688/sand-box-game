using SandBox.Core.Art;

namespace Core.Tests;

// 範囲外の大きな線（API 直叩き）で線のセル数が膨大にならないこと（Issue #212）と、
// 範囲内の線の結果が変わらないことを守る。
public class ArtStrokeHugeSegmentTests
{
    private static readonly ArtColor Red = new(255, 0, 0);

    [Fact]
    public void Move_huge_segment_across_the_canvas_paints_only_the_cells_inside()
    {
        var canvas = new ArtCanvas(16);
        ArtStroke stroke = canvas.BeginStroke(ArtTool.Paint, Red);

        stroke.Move(int.MinValue, 5);
        int changed = stroke.Move(int.MaxValue, 5);

        Assert.Equal(16, changed);
        for (int x = 0; x < 16; x++)
        {
            Assert.Equal(Red, canvas.Sample(x, 5));
        }
    }

    [Fact]
    public void Move_segment_entirely_outside_the_canvas_paints_nothing()
    {
        var canvas = new ArtCanvas(16);
        ArtStroke stroke = canvas.BeginStroke(ArtTool.Paint, Red);

        stroke.Move(-1000, -1000);
        int changed = stroke.Move(-1000, -900);

        Assert.Equal(0, changed);
    }

    [Fact]
    public void Move_inside_segment_keeps_the_same_cells_as_before()
    {
        var canvas = new ArtCanvas(16);
        ArtStroke stroke = canvas.BeginStroke(ArtTool.Paint, Red);

        stroke.Move(0, 0);
        int changed = stroke.Move(3, 0);

        Assert.Equal(3, changed);
    }

    [Fact]
    public void TryClipToRect_inside_segment_is_unchanged()
    {
        Assert.True(LineRasterizer.TryClipToRect(2, 3, 9, 7, 16, out var s, out var e));
        Assert.Equal((2, 3), s);
        Assert.Equal((9, 7), e);
    }

    [Fact]
    public void TryClipToRect_crossing_segment_is_cut_at_the_edges()
    {
        Assert.True(LineRasterizer.TryClipToRect(int.MinValue, 5, int.MaxValue, 5, 16, out var s, out var e));
        Assert.Equal((0, 5), s);
        Assert.Equal((15, 5), e);
    }

    [Fact]
    public void TryClipToRect_segment_missing_the_canvas_returns_false()
    {
        Assert.False(LineRasterizer.TryClipToRect(-100, -100, -50, -100, 16, out _, out _));
    }
}
