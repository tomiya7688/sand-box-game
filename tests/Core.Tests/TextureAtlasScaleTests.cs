using SandBox.Core;
using SandBox.Core.Art;
using Xunit;

namespace Core.Tests;

// 升を 64 画素にした atlas、絵の最近傍拡大（ScaleRgbaNearest）、手続きの模様の 4 倍拡大を確かめる。
public class TextureAtlasScaleTests
{
    private static readonly byte[] Red = { 255, 0, 0, 255 };
    private static readonly byte[] Blue = { 0, 0, 255, 255 };
    private static readonly byte[] Transparent = { 0, 0, 0, 0 };

    // 升 index の左上画素の添字（RGBA の 4 バイト単位、セル内の (x, y)）。
    private static int Px(int cellCol, int cellRow, int x, int y) =>
        ((cellRow * TextureAtlasLayout.TileSize + y) * TextureAtlasLayout.AtlasSize + cellCol * TextureAtlasLayout.TileSize + x) * 4;

    private static byte[] At(byte[] rgba, int x, int y)
    {
        int p = (y * TextureAtlasLayout.AtlasSize + x) * 4;
        return new[] { rgba[p], rgba[p + 1], rgba[p + 2], rgba[p + 3] };
    }

    // (x0, y0) を左上とする n × n 画素がすべて c であることを確かめる。
    private static void AssertBlock(byte[] rgba, int x0, int y0, int n, byte[] c)
    {
        for (int y = y0; y < y0 + n; y++)
            for (int x = x0; x < x0 + n; x++)
                Assert.Equal(c, At(rgba, x, y));
    }

    private static void Set(byte[] rgba, int size, int x, int y, byte[] c)
    {
        Array.Copy(c, 0, rgba, (y * size + x) * 4, 4);
    }

    // size 辺の絵。(0,0) を tl、(size-1, size-1) を br、任意で (mx, my) を mid。残りは透明。
    private static ArtTile Art(string name, int size, byte[] tl, byte[] br, (int x, int y, byte[] c)? mid = null)
    {
        var rgba = new byte[size * size * 4];
        Set(rgba, size, 0, 0, tl);
        Set(rgba, size, size - 1, size - 1, br);
        if (mid is { } m)
            Set(rgba, size, m.x, m.y, m.c);
        return new ArtTile(name, rgba, size);
    }

    [Fact]
    public void Constants_AreTheNewAtlasShape()
    {
        Assert.Equal(64, TextureAtlasLayout.TileSize);
        Assert.Equal(256, TextureAtlasLayout.AtlasSize);
        Assert.Equal(4, TextureAtlasLayout.Columns);
        Assert.Equal(4, TextureAtlasLayout.Rows);
        Assert.Equal(11, TextureAtlasLayout.ArtCapacity);
        Assert.Equal(4, TextureAtlasLayout.ProceduralScale);
    }

    [Fact]
    public void ScaleRgbaNearest_2To4_ReplicatesEachPixel()
    {
        byte[] input =
        {
            1, 2, 3, 4,      5, 6, 7, 8,       // 行 0: (0,0), (1,0)
            9, 10, 11, 12,   13, 14, 15, 16,   // 行 1: (0,1), (1,1)
        };
        byte[] output = TextureAtlasLayout.ScaleRgbaNearest(input, 2, 4);
        Assert.Equal(64, output.Length);

        for (int y = 0; y < 4; y++)
            for (int x = 0; x < 4; x++)
            {
                int src = ((y / 2) * 2 + x / 2) * 4;
                int dst = (y * 4 + x) * 4;
                for (int c = 0; c < 4; c++)
                    Assert.Equal(input[src + c], output[dst + c]);
            }
    }

    [Fact]
    public void ScaleRgbaNearest_SameSize_ReturnsEqualCopy()
    {
        byte[] input = Enumerable.Range(0, 1024).Select(i => (byte)i).ToArray();
        byte[] output = TextureAtlasLayout.ScaleRgbaNearest(input, 16, 16);
        Assert.NotSame(input, output);
        Assert.Equal(input, output);
    }

    [Theory]
    [InlineData(3, 4, 36)]
    [InlineData(16, 24, 1024)]
    [InlineData(16, 64, 1000)]
    public void ScaleRgbaNearest_Rejects(int sourceSize, int targetSize, int length)
    {
        Assert.Throws<ArgumentException>(() =>
            TextureAtlasLayout.ScaleRgbaNearest(new byte[length], sourceSize, targetSize));
    }

    [Fact]
    public void BuildPixels_LengthIsAtlasSquared()
    {
        Assert.Equal(65536, TextureAtlasLayout.BuildPixels().Length);
    }

    [Fact]
    public void BuildRgba_Art16_IsScaled4x()
    {
        ArtTile art = Art("a", 16, Red, Blue, (8, 8, new byte[] { 1, 2, 3, 128 }));
        byte[] rgba = TextureAtlasLayout.BuildRgba(new[] { art });

        // 升 5 は列 1・行 1、原点 (64, 64)。絵の 1 画素が 4 × 4 画素になる。
        AssertBlock(rgba, 64, 64, 4, Red);
        AssertBlock(rgba, 124, 124, 4, Blue);
        AssertBlock(rgba, 96, 96, 4, new byte[] { 1, 2, 3, 128 });
        Assert.Equal(Transparent, At(rgba, 68, 64));
    }

    [Fact]
    public void BuildRgba_Art32_IsScaled2x()
    {
        ArtTile art = Art("a", 32, Red, Blue, (16, 16, new byte[] { 9, 8, 7, 255 }));
        byte[] rgba = TextureAtlasLayout.BuildRgba(new[] { art });

        AssertBlock(rgba, 64, 64, 2, Red);
        AssertBlock(rgba, 126, 126, 2, Blue);
        AssertBlock(rgba, 96, 96, 2, new byte[] { 9, 8, 7, 255 });
        Assert.Equal(Transparent, At(rgba, 66, 64));
    }

    [Fact]
    public void BuildRgba_Art64_IsCopiedAsIs()
    {
        var pixels = new byte[64 * 64 * 4];
        for (int i = 0; i < pixels.Length; i++)
            pixels[i] = (byte)(i * 7 % 251);
        byte[] rgba = TextureAtlasLayout.BuildRgba(new[] { new ArtTile("a", pixels, 64) });

        for (int y = 0; y < 64; y++)
            for (int x = 0; x < 64; x++)
                for (int c = 0; c < 4; c++)
                    Assert.Equal(pixels[(y * 64 + x) * 4 + c], rgba[Px(1, 1, x, y) + c]);
    }

    [Theory]
    [InlineData(8, 256)]     // 辺 8 は許されない（長さは合う）
    [InlineData(48, 9216)]   // 辺 48 は 2 の冪でない
    [InlineData(128, 65536)] // 辺 128 は最大を超える
    [InlineData(32, 1024)]   // 辺 32 なのに長さが 16 の分
    public void BuildRgba_RejectsBadArtSize(int size, int length)
    {
        var art = new ArtTile("bad", new byte[length], size);
        Assert.Throws<ArgumentException>(() => TextureAtlasLayout.BuildRgba(new[] { art }));
    }

    [Fact]
    public void BuildRgba_MixedSizesLandInOrder()
    {
        byte[] c1 = { 10, 0, 0, 255 }, c2 = { 0, 10, 0, 255 };
        byte[] c3 = { 0, 0, 10, 255 }, c4 = { 10, 10, 0, 255 };
        byte[] c5 = { 0, 10, 10, 255 }, c6 = { 10, 0, 10, 255 };
        var arts = new[]
        {
            Art("a16", 16, c1, c2),
            Art("a32", 32, c3, c4),
            Art("a64", 64, c5, c6),
        };
        byte[] rgba = TextureAtlasLayout.BuildRgba(arts);

        // 升 5（列 1）、升 6（列 2）、升 7（列 3）。いずれも行 1、原点 y = 64。
        Assert.Equal(c1, At(rgba, 64, 64));
        Assert.Equal(c2, At(rgba, 127, 127));
        Assert.Equal(c3, At(rgba, 128, 64));
        Assert.Equal(c4, At(rgba, 191, 127));
        Assert.Equal(c5, At(rgba, 192, 64));
        Assert.Equal(c6, At(rgba, 255, 127));
    }

    [Fact]
    public void ScaleArtCellsForGain_Works_On64Cells()
    {
        var pixels = new byte[64 * 64 * 4];
        for (int i = 0; i < pixels.Length; i += 4)
        {
            pixels[i] = 110;
            pixels[i + 1] = 110;
            pixels[i + 2] = 110;
            pixels[i + 3] = 200;
        }
        byte[] rgba = TextureAtlasLayout.BuildRgba(new[] { new ArtTile("a", pixels, 64) });
        byte[] scaled = TextureAtlasLayout.ScaleArtCellsForGain(rgba, 1);

        Assert.Equal(new byte[] { 100, 100, 100, 200 }, At(scaled, 64, 64));
        Assert.Equal(new byte[] { 100, 100, 100, 200 }, At(scaled, 127, 127));

        // 模様の升（升 0）は変えない
        for (int y = 0; y < 64; y++)
            for (int x = 0; x < 64; x++)
                for (int c = 0; c < 4; c++)
                    Assert.Equal(rgba[(y * 256 + x) * 4 + c], scaled[(y * 256 + x) * 4 + c]);
    }

    [Theory]
    [InlineData("speckle", 0f, 0f, 0.001953125f, 0.001953125f)]
    [InlineData("speckle", 1f, 1f, 0.248046875f, 0.248046875f)]
    [InlineData("flat", 0f, 0f, 0.001953125f, 0.251953125f)]
    public void CellUv_ExactValues(string pattern, float u, float v, float expectedU, float expectedV)
    {
        var uv = TextureAtlasLayout.CellUv(pattern, u, v);
        Assert.Equal(expectedU, uv.X);
        Assert.Equal(expectedV, uv.Y);
    }
}
