namespace SandBox.Core;

/// <summary>
/// 画素バッファ（RGBA、1 画素 4 バイト、行優先）。Godot の Image に依存しない。
/// </summary>
public sealed record PixelBuffer(int Width, int Height, byte[] Rgba)
{
    /// <summary>幅・高さが正で、Rgba の長さが Width × Height × 4 と一致していること。</summary>
    public int Width { get; init; } = Validate(Width, Height, Rgba);

    private static int Validate(int width, int height, byte[] rgba)
    {
        if (width <= 0 || height <= 0)
        {
            throw new ArgumentException("幅と高さは 1 以上である必要があります。");
        }

        if (rgba is null || rgba.Length != (long)width * height * 4)
        {
            throw new ArgumentException("Rgba の長さは Width × Height × 4 と一致する必要があります。");
        }

        return width;
    }

    /// <summary>(x, y) の画素の RGB を返す。範囲外は ArgumentOutOfRangeException。</summary>
    public Rgb8 At(int x, int y)
    {
        if ((uint)x >= (uint)Width)
        {
            throw new ArgumentOutOfRangeException(nameof(x));
        }

        if ((uint)y >= (uint)Height)
        {
            throw new ArgumentOutOfRangeException(nameof(y));
        }

        var i = (y * Width + x) * 4;
        return new Rgb8(Rgba[i], Rgba[i + 1], Rgba[i + 2]);
    }
}
