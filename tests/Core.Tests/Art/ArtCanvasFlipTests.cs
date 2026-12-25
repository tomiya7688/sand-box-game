using SandBox.Core.Art;

namespace Core.Tests;

// 左右反転（現在のレイヤーの画素の並びだけを変える）を守る。
public class ArtCanvasFlipTests
{
    private static readonly ArtColor Red = new(255, 0, 0, 255);
    private static readonly ArtColor Blue = new(0, 0, 255, 255);

    [Fact]
    public void FlipHorizontal_SwapsEdgePixels()
    {
        var canvas = new ArtCanvas(16);
        canvas.Paint(0, 0, Red);
        canvas.Paint(15, 0, Blue);

        bool changed = canvas.FlipHorizontal();

        Assert.True(changed);
        Assert.Equal(Blue, canvas.Sample(0, 0));
        Assert.Equal(Red, canvas.Sample(15, 0));
    }

    [Fact]
    public void FlipHorizontal_TwiceRestoresOriginal()
    {
        var canvas = new ArtCanvas(16);
        canvas.Paint(2, 5, Red);
        canvas.Paint(13, 9, Blue);
        byte[] original = canvas.CompositeRgba();

        canvas.FlipHorizontal();
        canvas.FlipHorizontal();

        Assert.Equal(original, canvas.CompositeRgba());
    }

    [Fact]
    public void FlipHorizontal_OnlyChangesCurrentLayerAndKeepsSize()
    {
        var canvas = new ArtCanvas(16);
        canvas.Paint(0, 0, Red);
        canvas.AddLayer("layer2");
        canvas.Paint(3, 3, Blue);
        canvas.SelectLayer("layer1");

        canvas.FlipHorizontal();

        Assert.Equal(16, canvas.Size);
        Assert.Equal(Red, canvas.Sample(15, 0));
        Assert.Equal(Blue, canvas.SampleLayer("layer2", 3, 3));
        Assert.Equal(ArtColor.Transparent, canvas.SampleLayer("layer2", 12, 3));
    }

    [Fact]
    public void FlipHorizontal_OnEmptyCanvas_DoesNothing()
    {
        var canvas = new ArtCanvas(16);

        bool changed = canvas.FlipHorizontal();

        Assert.False(changed);
        Assert.False(canvas.CanUndo);
    }

    [Fact]
    public void FlipHorizontal_CanBeUndone()
    {
        var canvas = new ArtCanvas(16);
        canvas.Paint(0, 0, Red);
        canvas.FlipHorizontal();

        Assert.True(canvas.Undo());

        Assert.Equal(Red, canvas.Sample(0, 0));
        Assert.Equal(ArtColor.Transparent, canvas.Sample(15, 0));
    }
}
