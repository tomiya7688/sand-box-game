namespace SandBox.Core;

/// <summary>画素の矩形（左上 X, Y と幅・高さ）。画素単位。</summary>
public readonly record struct PixelRect(int X, int Y, int Width, int Height);

/// <summary>矩形内の RGB 平均（0〜255）。</summary>
public readonly record struct RgbMean(double R, double G, double B);

/// <summary>
/// 画素バッファ上の測定（帯・窓・平均色・輝度・彩度）。Godot 型は使わない。
/// </summary>
public static class ImageMetrics
{
    /// <summary>
    /// 全幅の帯。top01 と bottom01 は 0〜1 の割合（top01 &lt; bottom01）。
    /// 行は floor(top × H) から ceil(bottom × H) まで。最低 1 行。
    /// </summary>
    public static PixelRect Band(PixelBuffer img, double top01, double bottom01)
    {
        ArgumentNullException.ThrowIfNull(img);
        if (top01 < 0 || bottom01 > 1 || !(top01 < bottom01))
        {
            throw new ArgumentOutOfRangeException(nameof(top01), "0 <= top01 < bottom01 <= 1 である必要があります。");
        }

        // 丸め誤差で y が H（画像の外）になるのを防ぐ: y は 0〜H-1、終わりは H 以下に抑える。
        var y = Math.Clamp((int)Math.Floor(Math.Round(top01 * img.Height, 9)), 0, Math.Max(0, img.Height - 1));
        var end = Math.Min((int)Math.Ceiling(Math.Round(bottom01 * img.Height, 9)), img.Height);
        var height = Math.Max(1, end - y);
        return new PixelRect(0, y, img.Width, height);
    }

    /// <summary>
    /// (x, y) を中心とした (2 × half + 1) 四方の矩形。画像の内側に切り詰める。
    /// 中心が画像の外なら ArgumentOutOfRangeException。
    /// </summary>
    public static PixelRect WindowAround(PixelBuffer img, int x, int y, int half)
    {
        ArgumentNullException.ThrowIfNull(img);
        if (half < 0)
        {
            throw new ArgumentOutOfRangeException(nameof(half));
        }

        if ((uint)x >= (uint)img.Width)
        {
            throw new ArgumentOutOfRangeException(nameof(x));
        }

        if ((uint)y >= (uint)img.Height)
        {
            throw new ArgumentOutOfRangeException(nameof(y));
        }

        var left = Math.Max(0, x - half);
        var top = Math.Max(0, y - half);
        var right = Math.Min(img.Width - 1, x + half);
        var bottom = Math.Min(img.Height - 1, y + half);
        return new PixelRect(left, top, right - left + 1, bottom - top + 1);
    }

    /// <summary>矩形内の RGB 平均。矩形が画像の外または空なら ArgumentOutOfRangeException。</summary>
    public static RgbMean MeanColor(PixelBuffer img, PixelRect r)
    {
        ArgumentNullException.ThrowIfNull(img);
        if (r.Width <= 0 || r.Height <= 0
            || r.X < 0 || r.Y < 0
            || r.X + r.Width > img.Width || r.Y + r.Height > img.Height)
        {
            throw new ArgumentOutOfRangeException(nameof(r), "矩形が画像の外、または空です。");
        }

        double sumR = 0, sumG = 0, sumB = 0;
        for (var py = r.Y; py < r.Y + r.Height; py++)
        {
            for (var px = r.X; px < r.X + r.Width; px++)
            {
                var i = (py * img.Width + px) * 4;
                sumR += img.Rgba[i];
                sumG += img.Rgba[i + 1];
                sumB += img.Rgba[i + 2];
            }
        }

        var n = (double)r.Width * r.Height;
        return new RgbMean(sumR / n, sumG / n, sumB / n);
    }

    /// <summary>輝度（Rec.709 の係数）。入力も結果も 0〜255 のまま。</summary>
    public static double Luminance(double r, double g, double b)
    {
        return 0.2126 * r + 0.7152 * g + 0.0722 * b;
    }

    /// <summary>矩形内の平均輝度（0〜255）。</summary>
    public static double MeanLuminance(PixelBuffer img, PixelRect r)
    {
        var m = MeanColor(img, r);
        return Luminance(m.R, m.G, m.B);
    }

    /// <summary>
    /// 矩形内の画素ごとの輝度の母標準偏差（0〜255）。矩形が画像の外または空なら ArgumentOutOfRangeException。
    /// </summary>
    public static double LuminanceStdDev(PixelBuffer img, PixelRect r)
    {
        ArgumentNullException.ThrowIfNull(img);
        if (r.Width <= 0 || r.Height <= 0
            || r.X < 0 || r.Y < 0
            || r.X + r.Width > img.Width || r.Y + r.Height > img.Height)
        {
            throw new ArgumentOutOfRangeException(nameof(r), "矩形が画像の外、または空です。");
        }

        var n = (double)r.Width * r.Height;
        double sum = 0;
        for (var py = r.Y; py < r.Y + r.Height; py++)
        {
            for (var px = r.X; px < r.X + r.Width; px++)
            {
                sum += PixelLuminance(img, px, py);
            }
        }

        // 2 パスで求める（一様な矩形で正確に 0 になる）
        var mean = sum / n;
        double sq = 0;
        for (var py = r.Y; py < r.Y + r.Height; py++)
        {
            for (var px = r.X; px < r.X + r.Width; px++)
            {
                var d = PixelLuminance(img, px, py) - mean;
                sq += d * d;
            }
        }

        return Math.Sqrt(sq / n);
    }

    private static double PixelLuminance(PixelBuffer img, int x, int y)
    {
        var i = (y * img.Width + x) * 4;
        return Luminance(img.Rgba[i], img.Rgba[i + 1], img.Rgba[i + 2]);
    }

    /// <summary>
    /// 2 枚の画像の矩形内で、いずれかのチャンネル（R, G, B）の差が tolerance を超える画素の割合（0〜1）。
    /// 大きさが違う、または矩形が画像の外・空なら ArgumentOutOfRangeException。
    /// </summary>
    public static double DiffRatio(PixelBuffer a, PixelBuffer b, PixelRect r, int tolerance)
    {
        ArgumentNullException.ThrowIfNull(a);
        ArgumentNullException.ThrowIfNull(b);
        if (a.Width != b.Width || a.Height != b.Height)
        {
            throw new ArgumentOutOfRangeException(nameof(b), "2 枚の画像の大きさが違います。");
        }

        if (r.Width <= 0 || r.Height <= 0
            || r.X < 0 || r.Y < 0
            || r.X + r.Width > a.Width || r.Y + r.Height > a.Height)
        {
            throw new ArgumentOutOfRangeException(nameof(r), "矩形が画像の外、または空です。");
        }

        long changed = 0;
        for (var py = r.Y; py < r.Y + r.Height; py++)
        {
            for (var px = r.X; px < r.X + r.Width; px++)
            {
                var i = (py * a.Width + px) * 4;
                if (Math.Abs(a.Rgba[i] - b.Rgba[i]) > tolerance
                    || Math.Abs(a.Rgba[i + 1] - b.Rgba[i + 1]) > tolerance
                    || Math.Abs(a.Rgba[i + 2] - b.Rgba[i + 2]) > tolerance)
                {
                    changed++;
                }
            }
        }

        return (double)changed / ((long)r.Width * r.Height);
    }

    /// <summary>彩度 (max − min) / max。max が 0 なら 0。</summary>
    public static double Saturation(RgbMean m)
    {
        var max = Math.Max(m.R, Math.Max(m.G, m.B));
        var min = Math.Min(m.R, Math.Min(m.G, m.B));
        if (max == 0)
        {
            return 0;
        }

        return (max - min) / max;
    }
}
