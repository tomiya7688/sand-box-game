using SandBox.Core.Art;

namespace Core.Tests;

// ArtTile.Tile2x2（継ぎ目の確認用に、絵を 2×2 に並べる純粋関数）を守る。
public class ArtTileTile2x2Tests
{
    private static byte[] Solid2x2()
    {
        // 画素ごとに違う値（R = 画素の添字 * 10 + 1 など）にして、置かれた位置を取り違えないようにする。
        var rgba = new byte[2 * 2 * 4];
        for (int i = 0; i < 4; i++)
        {
            rgba[i * 4] = (byte)(i * 10 + 1);
            rgba[i * 4 + 1] = (byte)(i * 10 + 2);
            rgba[i * 4 + 2] = (byte)(i * 10 + 3);
            rgba[i * 4 + 3] = 255;
        }
        return rgba;
    }

    [Fact]
    public void Tile2x2_puts_the_image_in_all_four_cells()
    {
        byte[] source = Solid2x2();

        byte[] result = ArtTile.Tile2x2(source, 2, 2);

        // 出力は幅・高さが 2 倍（4×4）。
        Assert.Equal(4 * 4 * 4, result.Length);
        for (int oy = 0; oy < 4; oy++)
        {
            for (int ox = 0; ox < 4; ox++)
            {
                int src = ((oy % 2) * 2 + (ox % 2)) * 4;
                int dst = (oy * 4 + ox) * 4;
                Assert.Equal(source[src], result[dst]);
                Assert.Equal(source[src + 1], result[dst + 1]);
                Assert.Equal(source[src + 2], result[dst + 2]);
                Assert.Equal(source[src + 3], result[dst + 3]);
            }
        }
    }

    [Fact]
    public void Tile2x2_with_a_1x1_image_gives_four_copies_of_the_pixel()
    {
        byte[] source = { 9, 8, 7, 200 };

        byte[] result = ArtTile.Tile2x2(source, 1, 1);

        Assert.Equal(2 * 2 * 4, result.Length);
        for (int i = 0; i < 4; i++)
        {
            Assert.Equal(new byte[] { 9, 8, 7, 200 }, result[(i * 4)..(i * 4 + 4)]);
        }
    }

    [Fact]
    public void Tile2x2_throws_ArgumentException_when_the_length_does_not_match()
    {
        byte[] tooShort = new byte[2 * 2 * 4 - 1];

        Assert.Throws<ArgumentException>(() => ArtTile.Tile2x2(tooShort, 2, 2));
    }

    [Fact]
    public void Tile2x2_throws_when_width_or_height_is_below_one()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => ArtTile.Tile2x2(Array.Empty<byte>(), 0, 1));
        Assert.Throws<ArgumentOutOfRangeException>(() => ArtTile.Tile2x2(Array.Empty<byte>(), 1, 0));
    }
}
