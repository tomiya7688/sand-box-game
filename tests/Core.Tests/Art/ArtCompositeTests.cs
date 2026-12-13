using SandBox.Core.Art;

namespace Core.Tests;

// アルファ合成（下から上へ Over を重ねる）を守る。期待値は移植元の Rust 版と Pillow の値。
public class ArtCompositeTests
{
    private static readonly ArtColor Base = new(200, 100, 50, 255);
    private static readonly ArtColor Half = new(10, 20, 30, 128);

    // 移植元の組の並び (上, 下, 期待結果)。
    [Theory]
    [InlineData(3, 3, 0, 254, 254, 2, 127, 128, 4, 3, 0, 255)]
    [InlineData(10, 20, 30, 0, 200, 100, 50, 77, 200, 100, 50, 77)]
    [InlineData(10, 20, 30, 255, 200, 100, 50, 77, 10, 20, 30, 255)]
    [InlineData(10, 20, 30, 128, 0, 0, 0, 0, 10, 20, 30, 128)]
    [InlineData(255, 255, 255, 1, 0, 0, 0, 255, 1, 1, 1, 255)]
    [InlineData(0, 0, 0, 254, 255, 255, 255, 255, 1, 1, 1, 255)]
    [InlineData(255, 0, 0, 128, 0, 0, 255, 128, 170, 0, 85, 192)]
    [InlineData(2, 0, 1, 0, 109, 254, 127, 254, 109, 254, 127, 254)]
    [InlineData(1, 31, 203, 127, 2, 2, 157, 92, 1, 23, 191, 173)]
    [InlineData(127, 1, 105, 254, 238, 232, 127, 124, 127, 1, 105, 254)]
    [InlineData(128, 175, 147, 37, 254, 129, 255, 1, 131, 174, 149, 38)]
    [InlineData(160, 129, 233, 1, 242, 33, 128, 228, 242, 33, 128, 228)]
    [InlineData(10, 20, 30, 128, 200, 100, 50, 255, 105, 60, 40, 255)]
    [InlineData(100, 150, 200, 10, 50, 60, 70, 20, 67, 91, 114, 29)]
    [InlineData(10, 20, 30, 1, 200, 100, 50, 255, 199, 100, 50, 255)]
    [InlineData(10, 20, 30, 254, 200, 100, 50, 255, 11, 20, 30, 255)]
    public void Over_MatchesReferenceVectors(
        byte sr, byte sg, byte sb, byte sa,
        byte dr, byte dg, byte db, byte da,
        byte er, byte eg, byte eb, byte ea)
    {
        ArtColor result = ArtColor.Over(new ArtColor(sr, sg, sb, sa), new ArtColor(dr, dg, db, da));

        Assert.Equal(new ArtColor(er, eg, eb, ea), result);
    }

    // layer1 の (0,0) が Base、layer2（選択中）の (0,0) が Half の 2 枚。
    private static ArtCanvas TwoLayers()
    {
        var canvas = new ArtCanvas(16);
        canvas.Paint(0, 0, Base);
        canvas.AddLayer("layer2");
        canvas.Paint(0, 0, Half);
        return canvas;
    }

    [Fact]
    public void Composite_EmptyCanvas_AllZeroBytes()
    {
        byte[] rgba = new ArtCanvas(16).CompositeRgba();

        Assert.Equal(1024, rgba.Length);
        Assert.All(rgba, b => Assert.Equal(0, b));
    }

    [Fact]
    public void Composite_TwoLayers_UpperOverLower()
    {
        Assert.Equal(new ArtColor(105, 60, 40, 255), TwoLayers().CompositePixel(0, 0));
    }

    [Fact]
    public void Composite_ReorderedLayers_ChangesResult()
    {
        ArtCanvas canvas = TwoLayers();

        canvas.MoveLayer(LayerMove.Down);

        Assert.Equal(Base, canvas.CompositePixel(0, 0));
    }

    [Fact]
    public void Composite_ThreeLayers_BottomToTop()
    {
        var canvas = new ArtCanvas(16);
        canvas.Paint(0, 0, new ArtColor(255, 0, 0, 128));
        canvas.AddLayer("layer2");
        canvas.Paint(0, 0, new ArtColor(0, 0, 255, 128));
        canvas.AddLayer("layer3");
        canvas.Paint(0, 0, new ArtColor(0, 255, 0, 128));

        Assert.Equal(new ArtColor(36, 146, 73, 224), canvas.CompositePixel(0, 0));
    }

    [Fact]
    public void Composite_UntouchedUpperLayer_LeavesBelow()
    {
        var canvas = new ArtCanvas(16);
        canvas.Paint(0, 0, Base);
        canvas.AddLayer("layer2");

        Assert.Equal(Base, canvas.CompositePixel(0, 0));
    }

    [Fact]
    public void Composite_UpperPixelAlpha0_LeavesBelow()
    {
        var canvas = new ArtCanvas(16);
        canvas.Paint(0, 0, Base);
        canvas.AddLayer("layer2");
        canvas.Paint(0, 0, new ArtColor(255, 0, 0));
        canvas.Paint(0, 0, new ArtColor(9, 9, 9, 0));

        Assert.Equal(Base, canvas.CompositePixel(0, 0));
        byte[] rgba = canvas.CompositeRgba();
        Assert.Equal(new byte[] { 200, 100, 50, 255 }, rgba[0..4]);
    }

    [Fact]
    public void Composite_HiddenLayer_IsSkipped()
    {
        ArtCanvas canvas = TwoLayers();

        canvas.SetLayerVisible(false, "layer2");
        Assert.Equal(Base, canvas.CompositePixel(0, 0));

        canvas.SetLayerVisible(true, "layer2");
        Assert.Equal(new ArtColor(105, 60, 40, 255), canvas.CompositePixel(0, 0));
    }

    [Fact]
    public void Composite_HiddenActiveLayer_StillPaintable()
    {
        var canvas = new ArtCanvas(16);
        var red = new ArtColor(255, 0, 0);
        canvas.SetLayerVisible(false);

        Assert.True(canvas.Paint(5, 5, red));
        Assert.Equal(ArtColor.Transparent, canvas.CompositePixel(5, 5));

        canvas.SetLayerVisible(true);
        Assert.Equal(red, canvas.CompositePixel(5, 5));
    }

    [Fact]
    public void CompositeRgba_Layout_IsRowMajorRgba()
    {
        var canvas = new ArtCanvas(16);
        canvas.Paint(3, 2, new ArtColor(1, 2, 3, 4));

        byte[] rgba = canvas.CompositeRgba();

        Assert.Equal(new byte[] { 1, 2, 3, 4 }, rgba[140..144]);
        for (int i = 0; i < rgba.Length; i++)
        {
            if (i < 140 || i >= 144)
            {
                Assert.Equal(0, rgba[i]);
            }
        }
    }

    [Fact]
    public void CompositePixel_OutOfRange_Throws()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => new ArtCanvas(16).CompositePixel(16, 0));
    }
}
