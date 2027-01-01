using SandBox.Core;
using Xunit;

namespace Core.Tests;

/// <summary>
/// PixelBuffer と ImageMetrics（画素バッファ上の測定）。出典は
/// .superpowers/sdd/2026-12-15-visual-phase1/task-3-brief.md の仕様。
/// </summary>
public class ImageMetricsTests
{
    private static PixelBuffer Solid(int width, int height, byte r, byte g, byte b)
    {
        var rgba = new byte[width * height * 4];
        for (var i = 0; i < rgba.Length; i += 4)
        {
            rgba[i] = r;
            rgba[i + 1] = g;
            rgba[i + 2] = b;
            rgba[i + 3] = 255;
        }

        return new PixelBuffer(width, height, rgba);
    }

    private static void SetPixel(PixelBuffer img, int x, int y, byte r, byte g, byte b)
    {
        var i = (y * img.Width + x) * 4;
        img.Rgba[i] = r;
        img.Rgba[i + 1] = g;
        img.Rgba[i + 2] = b;
        img.Rgba[i + 3] = 255;
    }

    [Fact]
    public void Ctor_LengthMismatch_Throws()
    {
        Assert.Throws<ArgumentException>(() => new PixelBuffer(2, 2, new byte[15]));
    }

    [Fact]
    public void Ctor_ZeroWidth_Throws()
    {
        Assert.Throws<ArgumentException>(() => new PixelBuffer(0, 2, new byte[0]));
    }

    [Fact]
    public void MeanColor_SolidImage_ReturnsThatColor()
    {
        var img = Solid(3, 2, 10, 20, 30);

        var m = ImageMetrics.MeanColor(img, new PixelRect(0, 0, 3, 2));

        Assert.Equal(10, m.R, 6);
        Assert.Equal(20, m.G, 6);
        Assert.Equal(30, m.B, 6);
    }

    [Fact]
    public void MeanColor_RightHalfOfGradient_ReturnsRightHalfMean()
    {
        // 左半分は R=0、右半分は R=200 の 4x2 画像。
        var img = Solid(4, 2, 0, 0, 0);
        for (var y = 0; y < 2; y++)
        {
            SetPixel(img, 2, y, 200, 0, 0);
            SetPixel(img, 3, y, 200, 0, 0);
        }

        var m = ImageMetrics.MeanColor(img, new PixelRect(2, 0, 2, 2));

        Assert.Equal(200, m.R, 6);
        Assert.Equal(0, m.G, 6);
        Assert.Equal(0, m.B, 6);
    }

    [Fact]
    public void MeanColor_PixelsOutsideRect_DoNotAffectResult()
    {
        // 矩形の外側（x=0,1）は白。矩形内（x=2,3）は R=10 だけ。
        var img = Solid(4, 1, 255, 255, 255);
        SetPixel(img, 2, 0, 10, 10, 10);
        SetPixel(img, 3, 0, 10, 10, 10);

        var m = ImageMetrics.MeanColor(img, new PixelRect(2, 0, 2, 1));

        Assert.Equal(10, m.R, 6);
        Assert.Equal(10, m.G, 6);
        Assert.Equal(10, m.B, 6);
    }

    [Theory]
    [InlineData(255, 255, 255, 255.0)]
    [InlineData(0, 0, 0, 0.0)]
    [InlineData(0, 255, 0, 0.7152 * 255)]
    public void Luminance_UsesRec709Weights(double r, double g, double b, double expected)
    {
        Assert.Equal(expected, ImageMetrics.Luminance(r, g, b), 6);
    }

    [Fact]
    public void MeanLuminance_DarkBand_IsLowerThanSurroundings()
    {
        // 10 行。0〜3 行と 6〜9 行は明るく、4〜5 行は暗い帯（AO を模す）。
        var img = Solid(2, 10, 200, 200, 200);
        for (var y = 4; y <= 5; y++)
        {
            SetPixel(img, 0, y, 50, 50, 50);
            SetPixel(img, 1, y, 50, 50, 50);
        }

        var band = ImageMetrics.Band(img, 0.4, 0.6);
        var surroundings = new PixelRect(0, 0, 2, 4);

        Assert.True(
            ImageMetrics.MeanLuminance(img, band) < ImageMetrics.MeanLuminance(img, surroundings));
    }

    [Fact]
    public void Saturation_Gray_IsZero()
    {
        Assert.Equal(0, ImageMetrics.Saturation(new RgbMean(128, 128, 128)), 6);
    }

    [Fact]
    public void Saturation_PureRed_IsOne()
    {
        Assert.Equal(1, ImageMetrics.Saturation(new RgbMean(255, 0, 0)), 6);
    }

    [Fact]
    public void Band_Height100_TopTenPercent_IsRows0To10()
    {
        var img = Solid(1, 100, 0, 0, 0);

        var r = ImageMetrics.Band(img, 0, 0.1);

        Assert.Equal(0, r.Y);
        Assert.Equal(10, r.Height);
        Assert.Equal(0, r.X);
        Assert.Equal(1, r.Width);
    }

    [Fact]
    public void Band_Height100_MiddleBand_IsRows40To50()
    {
        var img = Solid(1, 100, 0, 0, 0);

        var r = ImageMetrics.Band(img, 0.4, 0.5);

        Assert.Equal(40, r.Y);
        Assert.Equal(10, r.Height);
    }

    [Fact]
    public void Band_Height100_ZeroToSevenPercent_IsSevenRows()
    {
        var img = Solid(1, 100, 0, 0, 0);

        var r = ImageMetrics.Band(img, 0.0, 0.07);

        Assert.Equal(0, r.Y);
        Assert.Equal(7, r.Height);
    }

    [Fact]
    public void Band_Height100_From29Percent_StartsAtRow29()
    {
        var img = Solid(1, 100, 0, 0, 0);

        var r = ImageMetrics.Band(img, 0.29, 0.5);

        Assert.Equal(29, r.Y);
        Assert.Equal(21, r.Height);
    }

    [Fact]
    public void DiffRatio_IdenticalImages_IsZero()
    {
        var a = Solid(4, 4, 10, 20, 30);
        var b = Solid(4, 4, 10, 20, 30);

        Assert.Equal(0.0, ImageMetrics.DiffRatio(a, b, new PixelRect(0, 0, 4, 4), 0));
    }

    [Fact]
    public void DiffRatio_OneOfSixteenPixelsChanged_IsOneSixteenth()
    {
        var a = Solid(4, 4, 0, 0, 0);
        var b = Solid(4, 4, 0, 0, 0);
        SetPixel(b, 2, 1, 255, 0, 0);

        Assert.Equal(1.0 / 16.0, ImageMetrics.DiffRatio(a, b, new PixelRect(0, 0, 4, 4), 0), 9);
    }

    [Fact]
    public void DiffRatio_DifferenceWithinTolerance_CountsAsSame()
    {
        var a = Solid(2, 2, 100, 100, 100);
        var b = Solid(2, 2, 103, 100, 100);

        Assert.Equal(0.0, ImageMetrics.DiffRatio(a, b, new PixelRect(0, 0, 2, 2), 3));
        Assert.Equal(1.0, ImageMetrics.DiffRatio(a, b, new PixelRect(0, 0, 2, 2), 2));
    }

    [Fact]
    public void DiffRatio_OnlyCountsInsideRect()
    {
        var a = Solid(4, 4, 0, 0, 0);
        var b = Solid(4, 4, 0, 0, 0);
        SetPixel(b, 0, 0, 255, 255, 255);

        // 左上の変化は、右下だけの矩形には入らない。
        Assert.Equal(0.0, ImageMetrics.DiffRatio(a, b, new PixelRect(2, 2, 2, 2), 0));
    }

    [Fact]
    public void DiffRatio_SizeMismatch_Throws()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() =>
            ImageMetrics.DiffRatio(Solid(4, 4, 0, 0, 0), Solid(4, 3, 0, 0, 0), new PixelRect(0, 0, 4, 3), 0));
    }

    [Theory]
    [InlineData(-1, 0, 2, 2)]
    [InlineData(0, 0, 5, 2)]
    [InlineData(0, 0, 0, 2)]
    [InlineData(3, 3, 2, 2)]
    public void DiffRatio_RectOutsideOrEmpty_Throws(int x, int y, int w, int h)
    {
        var a = Solid(4, 4, 0, 0, 0);
        var b = Solid(4, 4, 0, 0, 0);

        Assert.Throws<ArgumentOutOfRangeException>(() => ImageMetrics.DiffRatio(a, b, new PixelRect(x, y, w, h), 0));
    }

    [Fact]
    public void Band_TopAlmostOne_StaysInsideImage()
    {
        // 高さ 64 で top が 1 に極めて近いと、以前は y=64（画像の外の行）・高さ 1 を返していた。
        // 帯は必ず画像の内側（y + height &lt;= H、y &gt;= 0）に収まる。
        var img = Solid(1, 64, 0, 0, 0);

        var r = ImageMetrics.Band(img, 0.999999999999, 1.0);

        Assert.InRange(r.Y, 0, img.Height - 1);
        Assert.True(r.Y + r.Height <= img.Height, $"帯が画像の外に出ている: Y={r.Y}, Height={r.Height}");
        Assert.Equal(1, r.Height);
    }

    [Theory]
    [InlineData(-0.1, 0.5)]
    [InlineData(0.0, 1.1)]
    [InlineData(0.5, 0.5)]
    [InlineData(0.6, 0.4)]
    public void Band_InvalidRange_Throws(double top, double bottom)
    {
        var img = Solid(1, 100, 0, 0, 0);

        Assert.Throws<ArgumentOutOfRangeException>(() => ImageMetrics.Band(img, top, bottom));
    }

    [Theory]
    [InlineData(-1, 0)]
    [InlineData(3, 0)]
    [InlineData(0, -1)]
    [InlineData(0, 2)]
    [InlineData(2, 2)]
    public void PixelBuffer_At_OutOfRange_Throws(int x, int y)
    {
        var img = Solid(3, 2, 0, 0, 0);

        Assert.Throws<ArgumentOutOfRangeException>(() => img.At(x, y));
    }

    [Fact]
    public void MeanColor_RectOutsideImage_Throws()
    {
        var img = Solid(2, 2, 0, 0, 0);

        Assert.Throws<ArgumentOutOfRangeException>(
            () => ImageMetrics.MeanColor(img, new PixelRect(0, 0, 3, 1)));
    }

    [Fact]
    public void WindowAround_Center_IsFiveByFive()
    {
        var img = Solid(10, 10, 0, 0, 0);

        var r = ImageMetrics.WindowAround(img, 5, 5, 2);

        Assert.Equal(new PixelRect(3, 3, 5, 5), r);
    }

    [Fact]
    public void WindowAround_Corner_ClipsToThreeByThree()
    {
        var img = Solid(10, 10, 0, 0, 0);

        var r = ImageMetrics.WindowAround(img, 0, 0, 2);

        Assert.Equal(new PixelRect(0, 0, 3, 3), r);
    }

    // ---- LuminanceStdDev ----

    [Fact]
    public void LuminanceStdDev_Uniform_IsZero()
    {
        var img = Solid(6, 6, 90, 120, 200);

        Assert.Equal(0, ImageMetrics.LuminanceStdDev(img, new PixelRect(1, 1, 4, 4)), 9);
    }

    [Fact]
    public void LuminanceStdDev_BlackAndWhite_Is127Point5()
    {
        var img = Solid(2, 1, 0, 0, 0);
        SetPixel(img, 1, 0, 255, 255, 255);

        Assert.Equal(127.5, ImageMetrics.LuminanceStdDev(img, new PixelRect(0, 0, 2, 1)), 1e-6);
    }

    [Fact]
    public void LuminanceStdDev_IgnoresPixelsOutsideRect()
    {
        var img = Solid(6, 6, 100, 100, 100);
        SetPixel(img, 5, 5, 255, 0, 0);

        Assert.Equal(0, ImageMetrics.LuminanceStdDev(img, new PixelRect(0, 0, 4, 4)), 9);
    }

    [Fact]
    public void LuminanceStdDev_RectOutsideImage_Throws()
    {
        var img = Solid(4, 4, 0, 0, 0);

        Assert.Throws<ArgumentOutOfRangeException>(() => ImageMetrics.LuminanceStdDev(img, new PixelRect(2, 2, 3, 3)));
    }
}
