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

    // 画素の位置（x, y）を R と G に書いた、幅と高さが違う絵を作る。
    // 出力のどの画素がどの元画素から来たかを、R と G の値だけで確かめられる。
    private static byte[] PositionEncoded(int width, int height)
    {
        var rgba = new byte[width * height * 4];
        for (int y = 0; y < height; y++)
        {
            for (int x = 0; x < width; x++)
            {
                int i = (y * width + x) * 4;
                rgba[i] = (byte)x;
                rgba[i + 1] = (byte)y;
                rgba[i + 2] = 77;
                rgba[i + 3] = 255;
            }
        }
        return rgba;
    }

    [Theory]
    [InlineData(16, 8)]
    [InlineData(8, 16)]
    public void Tile2x2_of_a_non_square_image_doubles_both_sides_and_places_each_quadrant_from_its_source(int width, int height)
    {
        byte[] source = PositionEncoded(width, height);

        byte[] result = ArtTile.Tile2x2(source, width, height);

        int outWidth = width * 2;
        int outHeight = height * 2;
        Assert.Equal(outWidth * outHeight * 4, result.Length);

        // 左上・右上・左下・右下の順に、元の絵の (0,0)(1,0)(0,1)(1,1) の位置に置かれる。
        int[] quadrantX = { 0, 1, 0, 1 };
        int[] quadrantY = { 0, 0, 1, 1 };
        for (int q = 0; q < 4; q++)
        {
            for (int y = 0; y < height; y++)
            {
                for (int x = 0; x < width; x++)
                {
                    int ox = quadrantX[q] * width + x;
                    int oy = quadrantY[q] * height + y;
                    int dst = (oy * outWidth + ox) * 4;
                    Assert.Equal((byte)x, result[dst]);
                    Assert.Equal((byte)y, result[dst + 1]);
                    Assert.Equal((byte)77, result[dst + 2]);
                    Assert.Equal((byte)255, result[dst + 3]);
                }
            }
        }
    }

    [Fact]
    public void Tile2x2_throws_when_width_or_height_is_below_one()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => ArtTile.Tile2x2(Array.Empty<byte>(), 0, 1));
        Assert.Throws<ArgumentOutOfRangeException>(() => ArtTile.Tile2x2(Array.Empty<byte>(), 1, 0));
    }
}

// Tile2x2 の出力の長さを long で計算し、配列の上限を超えたら明示的に拒否する（Issue #147）。
public class ArtTileTile2x2OutputLengthTests
{
    // 11586 × 11586 の絵の 2×2 は 2^31 バイトを超え、int で計算すると負に折り返す（修正前の計算で確認）
    [Fact]
    public void OutputLength_over_the_array_limit_is_rejected_with_ArgumentException()
    {
        Assert.Throws<ArgumentException>(() => ArtTile.OutputLength(11586, 11586));
    }

    [Fact]
    public void OutputLength_just_under_the_limit_is_the_exact_size()
    {
        Assert.Equal(23170 * 23170 * 4, ArtTile.OutputLength(11585, 11585));
    }

    [Fact]
    public void OutputLength_small_image_is_four_times_the_input()
    {
        Assert.Equal(4 * 4 * 4 * 4, ArtTile.OutputLength(4, 4));
    }
}
