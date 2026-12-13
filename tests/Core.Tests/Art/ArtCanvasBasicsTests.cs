using SandBox.Core.Art;

namespace Core.Tests;

// ArtColor・ArtLayer・ArtCanvas の基本（ペイント・消しゴム・サンプル）を守る。
public class ArtCanvasBasicsTests
{
    // 256 画素のうち、透明でないものの数を数える。
    private static int CountOpaque(ArtCanvas canvas)
    {
        int count = 0;
        for (int y = 0; y < canvas.Size; y++)
        {
            for (int x = 0; x < canvas.Size; x++)
            {
                if (!canvas.Sample(x, y).IsTransparent)
                {
                    count++;
                }
            }
        }
        return count;
    }

    [Fact]
    public void NewCanvas_Is16x16_SingleTransparentLayer()
    {
        var canvas = new ArtCanvas(16);

        Assert.Equal(16, canvas.Size);
        Assert.Equal(1, canvas.LayerCount);
        Assert.Equal("layer1", canvas.ActiveLayerName);
        Assert.Equal(new[] { "layer1" }, canvas.LayerNames);
        for (int y = 0; y < canvas.Size; y++)
        {
            for (int x = 0; x < canvas.Size; x++)
            {
                Assert.Equal(ArtColor.Transparent, canvas.Sample(x, y));
            }
        }
    }

    [Fact]
    public void ArtColor_DefaultAlphaIs255()
    {
        Assert.Equal(255, new ArtColor(1, 2, 3).A);
        Assert.Equal(new ArtColor(1, 2, 3), new ArtColor(1, 2, 3, 255));
        Assert.Equal(new ArtColor(0, 0, 0, 0), ArtColor.Transparent);
        Assert.True(ArtColor.Transparent.IsTransparent);
    }

    [Fact]
    public void Paint_WritesPixel()
    {
        var canvas = new ArtCanvas(16);

        bool changed = canvas.Paint(3, 4, new ArtColor(10, 20, 30));

        Assert.True(changed);
        Assert.Equal(new ArtColor(10, 20, 30, 255), canvas.Sample(3, 4));
        Assert.Equal(ArtColor.Transparent, canvas.Sample(4, 3));
    }

    [Fact]
    public void Paint_SameColor_ReturnsFalse()
    {
        var canvas = new ArtCanvas(16);
        var color = new ArtColor(10, 20, 30);

        Assert.True(canvas.Paint(1, 1, color));
        Assert.False(canvas.Paint(1, 1, color));
    }

    [Fact]
    public void Erase_WritesTransparent()
    {
        var canvas = new ArtCanvas(16);
        canvas.Paint(5, 6, new ArtColor(200, 100, 50));

        Assert.True(canvas.Erase(5, 6));
        Assert.Equal(new ArtColor(0, 0, 0, 0), canvas.Sample(5, 6));
        Assert.False(canvas.Erase(5, 6));
    }

    [Fact]
    public void Paint_AlphaZero_IsNormalizedToTransparent()
    {
        var canvas = new ArtCanvas(16);
        var red = new ArtColor(255, 0, 0);
        canvas.Paint(2, 2, red);

        // アルファ 0 の色で描くと、透明（0,0,0,0）として書かれる。
        Assert.True(canvas.Paint(2, 2, new ArtColor(9, 9, 9, 0)));
        Assert.Equal(new ArtColor(0, 0, 0, 0), canvas.Sample(2, 2));

        // 既に透明の画素へアルファ 0 の色を描いても、変化なし。
        Assert.False(canvas.Paint(1, 1, new ArtColor(9, 9, 9, 0)));
    }

    [Theory]
    [InlineData(-1, 0)]
    [InlineData(0, -1)]
    [InlineData(16, 0)]
    [InlineData(0, 16)]
    [InlineData(16, 16)]
    [InlineData(int.MinValue, int.MaxValue)]
    public void Paint_OutOfRange_ReturnsFalseAndChangesNothing(int x, int y)
    {
        var canvas = new ArtCanvas(16);

        Assert.False(canvas.Paint(x, y, new ArtColor(1, 2, 3)));
        Assert.False(canvas.Erase(x, y));
        Assert.Equal(0, CountOpaque(canvas));
    }

    [Theory]
    [InlineData(-1, 0)]
    [InlineData(0, -1)]
    [InlineData(16, 0)]
    [InlineData(0, 16)]
    public void Sample_OutOfRange_Throws(int x, int y)
    {
        var canvas = new ArtCanvas(16);

        Assert.Throws<ArgumentOutOfRangeException>(() => canvas.Sample(x, y));
    }

    [Fact]
    public void Paint_DoesNotAffectOtherPixels()
    {
        var canvas = new ArtCanvas(16);

        canvas.Paint(0, 0, new ArtColor(1, 1, 1));
        canvas.Paint(7, 8, new ArtColor(2, 2, 2));
        canvas.Paint(15, 15, new ArtColor(3, 3, 3));

        Assert.Equal(3, CountOpaque(canvas));
    }
}
