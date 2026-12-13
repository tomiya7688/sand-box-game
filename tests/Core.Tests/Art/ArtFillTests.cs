using SandBox.Core.Art;

namespace Core.Tests;

// 塗りつぶし（4 近傍、選択中レイヤーの画素だけを見る）を守る。
public class ArtFillTests
{
    private static readonly ArtColor Red = new(255, 0, 0);
    private static readonly ArtColor Green = new(0, 255, 0);
    private static readonly ArtColor Blue = new(0, 0, 255);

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

    // 矩形の外周だけを描く。
    private static void DrawBox(ArtCanvas canvas, int x0, int y0, int x1, int y1, ArtColor color)
    {
        for (int y = y0; y <= y1; y++)
        {
            for (int x = x0; x <= x1; x++)
            {
                if (x == x0 || x == x1 || y == y0 || y == y1)
                {
                    canvas.Paint(x, y, color);
                }
            }
        }
    }

    [Fact]
    public void Fill_EmptyCanvas_FillsAll256()
    {
        var canvas = new ArtCanvas(16);

        Assert.Equal(256, canvas.Fill(0, 0, Red));
        for (int y = 0; y < canvas.Size; y++)
        {
            for (int x = 0; x < canvas.Size; x++)
            {
                Assert.Equal(Red, canvas.Sample(x, y));
            }
        }
    }

    [Fact]
    public void Fill_TransparentOnTransparent_ReturnsZero()
    {
        var canvas = new ArtCanvas(16);

        Assert.Equal(0, canvas.Fill(5, 5, ArtColor.Transparent));
        Assert.Equal(0, canvas.Fill(5, 5, new ArtColor(9, 9, 9, 0)));
    }

    [Fact]
    public void Fill_SameColor_ReturnsZero()
    {
        var canvas = new ArtCanvas(16);
        canvas.Fill(0, 0, Red);

        Assert.Equal(0, canvas.Fill(7, 7, Red));
    }

    [Fact]
    public void Fill_ClosedBox_StaysInside()
    {
        var canvas = new ArtCanvas(16);
        DrawBox(canvas, 4, 4, 8, 8, Blue);

        Assert.Equal(9, canvas.Fill(6, 6, Red));
        Assert.Equal(Red, canvas.Sample(6, 6));
        Assert.Equal(Blue, canvas.Sample(4, 4));
        Assert.True(canvas.Sample(0, 0).IsTransparent);
    }

    [Fact]
    public void Fill_OutsideClosedBox_Returns231()
    {
        var canvas = new ArtCanvas(16);
        DrawBox(canvas, 4, 4, 8, 8, Blue);

        Assert.Equal(231, canvas.Fill(0, 0, Green));
        Assert.True(canvas.Sample(6, 6).IsTransparent);
    }

    [Fact]
    public void Fill_DiagonalWall_DoesNotLeakThroughCorners()
    {
        var canvas = new ArtCanvas(16);
        for (int i = 0; i < canvas.Size; i++)
        {
            canvas.Paint(i, i, Blue);
        }

        Assert.Equal(120, canvas.Fill(15, 0, Red));
        Assert.True(canvas.Sample(0, 15).IsTransparent);
    }

    [Theory]
    [InlineData(-1, 0)]
    [InlineData(16, 0)]
    [InlineData(0, 16)]
    [InlineData(0, -1)]
    public void Fill_OutOfRange_ReturnsZero(int x, int y)
    {
        var canvas = new ArtCanvas(16);

        Assert.Equal(0, canvas.Fill(x, y, Red));
        Assert.Equal(0, CountOpaque(canvas));
    }

    [Fact]
    public void Fill_WithTransparentColor_ErasesRegion()
    {
        var canvas = new ArtCanvas(16);
        canvas.Paint(1, 1, Red);
        canvas.Paint(2, 1, Red);
        canvas.Paint(1, 2, Red);

        Assert.Equal(3, canvas.Fill(1, 1, ArtColor.Transparent));
        Assert.True(canvas.Sample(1, 1).IsTransparent);
        Assert.True(canvas.Sample(2, 1).IsTransparent);
        Assert.True(canvas.Sample(1, 2).IsTransparent);
    }

    [Fact]
    public void Fill_ComparesExactRgba()
    {
        var canvas = new ArtCanvas(16);
        var a = new ArtColor(10, 20, 30, 255);
        var b = new ArtColor(10, 20, 31, 255);
        canvas.Paint(0, 0, a);
        canvas.Paint(1, 0, b);

        Assert.Equal(1, canvas.Fill(0, 0, Red));
        Assert.Equal(b, canvas.Sample(1, 0));
    }
}
