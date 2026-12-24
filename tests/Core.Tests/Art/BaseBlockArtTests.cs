using SandBox.Core.Art;

namespace Core.Tests;

// base ブロックの草・土の絵の生成器を守る。色の規則は計画の「設計の規則」どおり。
public class BaseBlockArtTests
{
    private static readonly ArtColor GrassLight = new(0x70, 0xA3, 0x3E);
    private static readonly ArtColor GrassMid = new(0x53, 0x95, 0x36);
    private static readonly ArtColor GrassMidDark = new(0x3E, 0x7E, 0x2D);
    private static readonly ArtColor GrassDark = new(0x2E, 0x66, 0x25);
    private static readonly ArtColor Root = new(0x25, 0x53, 0x1F);

    private static readonly ArtColor[] GrassPalette = { GrassLight, GrassMid, GrassMidDark, GrassDark };

    // 上面の草だけは各成分を 0.90 倍して四捨五入する（側面と根元は変えない）。
    private static readonly ArtColor[] TopGrassPalette = GrassPalette.Select(Scale090).ToArray();

    private static byte Round090(byte v) => (byte)Math.Round(v * 0.90, MidpointRounding.AwayFromZero);

    private static ArtColor Scale090(ArtColor c) => new(Round090(c.R), Round090(c.G), Round090(c.B));

    // Rec.601 の輝度。
    private static double Luma(ArtColor c) => 0.299 * c.R + 0.587 * c.G + 0.114 * c.B;

    private static readonly ArtColor[] DirtPalette =
    {
        new(0x8B, 0x5A, 0x2B), new(0x7A, 0x4C, 0x22), new(0x6B, 0x42, 0x20), new(0x9A, 0x6A, 0x38),
    };

    private static ArtColor Pixel(ArtCanvas canvas, int x, int y) => canvas.CompositePixel(x, y);

    private static bool IsGreen(ArtColor c) => c.G > c.R && c.G > c.B;

    private static bool IsDirt(ArtColor c) => c.R > c.G && c.G > c.B;

    // 列 x の最初の土の行。
    private static int FirstDirtRow(ArtCanvas canvas, int x)
    {
        for (int y = 0; y < canvas.Size; y++)
        {
            if (IsDirt(Pixel(canvas, x, y)))
            {
                return y;
            }
        }

        return -1;
    }

    [Fact]
    public void Create_AllNames_Are32x32Opaque()
    {
        foreach (string name in BaseBlockArt.Names)
        {
            ArtCanvas canvas = BaseBlockArt.Create(name);
            Assert.Equal(32, canvas.Size);
            Assert.Equal(1, canvas.LayerCount);
            byte[] rgba = canvas.CompositeRgba();
            Assert.Equal(32 * 32 * 4, rgba.Length);
            for (int i = 3; i < rgba.Length; i += 4)
            {
                Assert.Equal(255, rgba[i]);
            }
        }
    }

    [Fact]
    public void Create_UnknownName_Throws()
    {
        Assert.Throws<ArgumentException>(() => BaseBlockArt.Create("marble"));
    }

    [Fact]
    public void Create_IsDeterministic()
    {
        foreach (string name in BaseBlockArt.Names)
        {
            ArtCanvas a = BaseBlockArt.Create(name);
            ArtCanvas b = BaseBlockArt.Create(name);
            Assert.True(a.CompositeRgba().SequenceEqual(b.CompositeRgba()));
            Assert.Equal(ArtProjectJson.Save(a), ArtProjectJson.Save(b));
        }
    }

    [Fact]
    public void Create_NamesProduceDifferentImages()
    {
        byte[] top = BaseBlockArt.Create("grass_top").CompositeRgba();
        byte[] side = BaseBlockArt.Create("grass_side").CompositeRgba();
        byte[] dirt = BaseBlockArt.Create("dirt").CompositeRgba();
        Assert.False(top.SequenceEqual(side));
        Assert.False(top.SequenceEqual(dirt));
        Assert.False(side.SequenceEqual(dirt));
    }

    [Fact]
    public void GrassTop_EveryPixelGreenDominant()
    {
        ArtCanvas canvas = BaseBlockArt.Create("grass_top");
        HashSet<ArtColor> used = new();
        for (int y = 0; y < 32; y++)
        {
            for (int x = 0; x < 32; x++)
            {
                ArtColor c = Pixel(canvas, x, y);
                Assert.True(IsGreen(c), $"({x},{y}) {c}");
                Assert.Contains(c, TopGrassPalette);
                used.Add(c);
            }
        }

        Assert.Equal(4, used.Count);
    }

    // 上面の草の 4 色は、元の草の色の各成分を 0.90 倍して四捨五入したもの（例: 明 #70A33E → (101,147,56)）。
    [Fact]
    public void GrassTop_FourColorsAreNinetyPercentOfGrassPalette()
    {
        Assert.Equal(new ArtColor(101, 147, 56), TopGrassPalette[0]);
        Assert.Equal(new ArtColor(75, 134, 49), TopGrassPalette[1]);
        Assert.Equal(new ArtColor(56, 113, 41), TopGrassPalette[2]);
        Assert.Equal(new ArtColor(41, 92, 33), TopGrassPalette[3]);
    }

    // 上面の平均輝度は、元の草の色の平均輝度の 0.90 倍（丸めの差は 1 以内）。
    [Fact]
    public void GrassTop_MeanLuminanceIsNinetyPercentOfOriginal()
    {
        ArtCanvas canvas = BaseBlockArt.Create("grass_top");
        double actual = 0;
        double original = 0;
        for (int y = 0; y < 32; y++)
        {
            for (int x = 0; x < 32; x++)
            {
                ArtColor c = Pixel(canvas, x, y);
                int index = Array.IndexOf(TopGrassPalette, c);
                Assert.True(index >= 0, $"({x},{y}) {c}");
                actual += Luma(c);
                original += Luma(GrassPalette[index]);
            }
        }

        double expected = 0.90 * original / (32 * 32);
        Assert.InRange(actual / (32 * 32), expected - 1.0, expected + 1.0);
    }

    // 側面の草の房は元の 4 色のまま（上面の係数を側面へ掛けない）。
    [Fact]
    public void GrassSide_TuftsKeepFullGrassPalette()
    {
        ArtCanvas canvas = BaseBlockArt.Create("grass_side");
        for (int x = 0; x < 32; x++)
        {
            int d = FirstDirtRow(canvas, x);
            for (int y = 0; y < d - 1; y++)
            {
                Assert.Contains(Pixel(canvas, x, y), GrassPalette);
            }
        }
    }

    [Fact]
    public void GrassSide_TopBandIsGrass_BottomIsDirt()
    {
        ArtCanvas canvas = BaseBlockArt.Create("grass_side");
        for (int x = 0; x < 32; x++)
        {
            for (int y = 0; y <= 3; y++)
            {
                Assert.True(IsGreen(Pixel(canvas, x, y)), $"({x},{y})");
            }

            for (int y = 6; y < 32; y++)
            {
                Assert.True(IsDirt(Pixel(canvas, x, y)), $"({x},{y})");
            }
        }
    }

    [Fact]
    public void GrassSide_EdgeDepthVariesWithinFourToSix()
    {
        ArtCanvas canvas = BaseBlockArt.Create("grass_side");
        HashSet<int> depths = new();
        for (int x = 0; x < 32; x++)
        {
            int d = FirstDirtRow(canvas, x);
            Assert.InRange(d, 4, 6);
            depths.Add(d);
        }

        Assert.Equal(3, depths.Count);
    }

    // 縁の深さは 2 列（x/2 のセル）ごとに決まる。同じセルの 2 列は同じ深さ。
    [Fact]
    public void GrassSide_ColumnPairsShareEdgeDepth()
    {
        ArtCanvas canvas = BaseBlockArt.Create("grass_side");
        for (int x = 0; x < 32; x += 2)
        {
            Assert.Equal(FirstDirtRow(canvas, x), FirstDirtRow(canvas, x + 1));
        }
    }

    // 隣のセル（x/2 が 1 つ違う）は、どこかで違う深さになる（縁が一直線にならない）。
    [Fact]
    public void GrassSide_NeighbouringCellsDifferSomewhere()
    {
        ArtCanvas canvas = BaseBlockArt.Create("grass_side");
        bool differs = false;
        for (int x = 0; x + 2 < 32; x += 2)
        {
            differs |= FirstDirtRow(canvas, x) != FirstDirtRow(canvas, x + 2);
        }

        Assert.True(differs);
    }

    [Fact]
    public void GrassSide_RootBandIsDarkestGreen()
    {
        ArtCanvas canvas = BaseBlockArt.Create("grass_side");
        for (int x = 0; x < 32; x++)
        {
            int d = FirstDirtRow(canvas, x);
            Assert.Equal(Root, Pixel(canvas, x, d - 1));
        }
    }

    // 草の房は 2x2 の単位で一色。画素ごとの乱数でも他のテストは通ってしまうので、ここで縛る。
    // grass_side は根元の帯（行 d-1）より上だけが房なので、ブロックの 2 行とも、
    // 2 列とも「y < d(x)-1」を満たす 2x2 だけを調べる（d は FirstDirtRow）。
    [Fact]
    public void GrassTufts_AlignedTwoByTwoBlocksAreSingleColour()
    {
        ArtCanvas top = BaseBlockArt.Create("grass_top");
        for (int y = 0; y < 32; y += 2)
        {
            for (int x = 0; x < 32; x += 2)
            {
                ArtColor c = Pixel(top, x, y);
                Assert.Equal(c, Pixel(top, x + 1, y));
                Assert.Equal(c, Pixel(top, x, y + 1));
                Assert.Equal(c, Pixel(top, x + 1, y + 1));
            }
        }

        ArtCanvas side = BaseBlockArt.Create("grass_side");
        int checkedBlocks = 0;
        for (int y = 0; y < 32; y += 2)
        {
            for (int x = 0; x < 32; x += 2)
            {
                int limit = Math.Min(FirstDirtRow(side, x), FirstDirtRow(side, x + 1)) - 1;
                if (y + 1 >= limit)
                {
                    continue;
                }

                checkedBlocks++;
                ArtColor c = Pixel(side, x, y);
                Assert.Equal(c, Pixel(side, x + 1, y));
                Assert.Equal(c, Pixel(side, x, y + 1));
                Assert.Equal(c, Pixel(side, x + 1, y + 1));
            }
        }

        Assert.True(checkedBlocks > 0);
    }

    [Fact]
    public void Dirt_NoGreenDominantPixel_AndFourColors()
    {
        ArtCanvas canvas = BaseBlockArt.Create("dirt");
        HashSet<ArtColor> used = new();
        for (int y = 0; y < 32; y++)
        {
            for (int x = 0; x < 32; x++)
            {
                ArtColor c = Pixel(canvas, x, y);
                Assert.True(IsDirt(c), $"({x},{y}) {c}");
                Assert.False(c.G > c.R);
                used.Add(c);
            }
        }

        Assert.Equal(4, used.Count);
    }

    [Fact]
    public void GrassSide_DirtPartMatchesDirtPalette()
    {
        ArtCanvas canvas = BaseBlockArt.Create("grass_side");
        for (int x = 0; x < 32; x++)
        {
            for (int y = FirstDirtRow(canvas, x); y < 32; y++)
            {
                Assert.Contains(Pixel(canvas, x, y), DirtPalette);
            }
        }
    }
}
