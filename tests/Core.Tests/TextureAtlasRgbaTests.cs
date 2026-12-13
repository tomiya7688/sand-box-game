using SandBox.Core;
using SandBox.Core.Art;
using Xunit;

namespace Core.Tests;

public class TextureAtlasRgbaTests
{
    private const int Tile = TextureAtlasLayout.TileSize;
    private const int Atlas = TextureAtlasLayout.AtlasSize;

    // 16x16 の絵。(0,0) 赤、(15,15) 青、(8,8) 半透明、他は透明。
    private static ArtTile MakeTile(string name)
    {
        var rgba = new byte[16 * 16 * 4];
        void Set(int x, int y, byte r, byte g, byte b, byte a)
        {
            int p = (y * 16 + x) * 4;
            rgba[p] = r; rgba[p + 1] = g; rgba[p + 2] = b; rgba[p + 3] = a;
        }
        Set(0, 0, 255, 0, 0, 255);
        Set(15, 15, 0, 0, 255, 255);
        Set(8, 8, 10, 20, 30, 128);
        return new ArtTile(name, rgba, 16);
    }

    private static int Px(int cellCol, int cellRow, int x, int y) =>
        ((cellRow * Tile + y) * Atlas + cellCol * Tile + x) * 4;

    private static readonly IReadOnlyList<ArtTile> None = Array.Empty<ArtTile>();

    [Fact]
    public void BuildRgba_NoArts_LengthIsAtlasSquaredTimes4() =>
        Assert.Equal(Atlas * Atlas * 4, TextureAtlasLayout.BuildRgba(None).Length);

    [Fact]
    public void BuildRgba_NoArts_PatternCellsMatchBuildPixels()
    {
        byte[] rgba = TextureAtlasLayout.BuildRgba(None);
        byte[] gray = TextureAtlasLayout.BuildPixels();
        for (int cell = 0; cell < 5; cell++)
            for (int y = 0; y < Tile; y++)
                for (int x = 0; x < Tile; x++)
                {
                    int p = Px(cell % 4, cell / 4, x, y);
                    byte g = gray[(cell / 4 * Tile + y) * Atlas + cell % 4 * Tile + x];
                    Assert.Equal(g, rgba[p]);
                    Assert.Equal(g, rgba[p + 1]);
                    Assert.Equal(g, rgba[p + 2]);
                    Assert.Equal(255, rgba[p + 3]);
                }
    }

    [Fact]
    public void BuildRgba_NoArts_UnusedCellsAreGray232()
    {
        byte[] rgba = TextureAtlasLayout.BuildRgba(None);
        for (int cell = 5; cell < 16; cell++)
            for (int y = 0; y < Tile; y++)
                for (int x = 0; x < Tile; x++)
                {
                    int p = Px(cell % 4, cell / 4, x, y);
                    Assert.Equal(232, rgba[p]);
                    Assert.Equal(232, rgba[p + 1]);
                    Assert.Equal(232, rgba[p + 2]);
                    Assert.Equal(255, rgba[p + 3]);
                }
    }

    [Fact]
    public void BuildRgba_OneArt_CellMatchesArtScaledNearest()
    {
        ArtTile art = MakeTile("a");
        byte[] rgba = TextureAtlasLayout.BuildRgba(new[] { art });
        byte[] expected = TextureAtlasLayout.ScaleRgbaNearest(art.Rgba, 16, Tile);
        for (int y = 0; y < Tile; y++)
            for (int x = 0; x < Tile; x++)
                for (int c = 0; c < 4; c++)
                    Assert.Equal(expected[(y * Tile + x) * 4 + c], rgba[Px(1, 1, x, y) + c]);
    }

    [Fact]
    public void BuildRgba_OneArt_OtherCellsUnchanged()
    {
        byte[] without = TextureAtlasLayout.BuildRgba(None);
        byte[] with = TextureAtlasLayout.BuildRgba(new[] { MakeTile("a") });
        for (int cell = 0; cell < 16; cell++)
        {
            if (cell == 5) continue;
            for (int y = 0; y < Tile; y++)
                for (int x = 0; x < Tile; x++)
                {
                    int p = Px(cell % 4, cell / 4, x, y);
                    for (int c = 0; c < 4; c++)
                        Assert.Equal(without[p + c], with[p + c]);
                }
        }
    }

    [Fact]
    public void BuildRgba_TwoArts_UseCells5And6()
    {
        ArtTile a = MakeTile("a");
        ArtTile b = new("b", Enumerable.Repeat((byte)77, 16 * 16 * 4).ToArray(), 16);
        byte[] rgba = TextureAtlasLayout.BuildRgba(new[] { a, b });
        // 升 6 は列 2・行 1。
        int p = Px(2, 1, 3, 4);
        Assert.Equal(77, rgba[p]);
        Assert.Equal(77, rgba[p + 3]);
        // 升 5 は 1 枚目のまま（左上は赤）。
        Assert.Equal(255, rgba[Px(1, 1, 0, 0)]);
    }

    public static IEnumerable<object[]> InvalidArts()
    {
        yield return new object[] { Enumerable.Range(0, 12).Select(i => MakeTile("a" + i)).ToList() };
        yield return new object[] { new List<ArtTile> { new("a", new byte[1023], 16) } };
        yield return new object[] { new List<ArtTile> { MakeTile("a"), MakeTile("a") } };
    }

    [Theory]
    [MemberData(nameof(InvalidArts))]
    public void BuildRgba_Invalid_Throws(List<ArtTile> arts) =>
        Assert.Throws<ArgumentException>(() => TextureAtlasLayout.BuildRgba(arts));

    [Theory]
    [InlineData(255, 232)]
    [InlineData(128, 116)]
    [InlineData(100, 91)]
    [InlineData(10, 9)]
    [InlineData(0, 0)]
    public void ScaleArtCellsForGain_RoundsPerChannel(int input, int expected)
    {
        byte[] rgba = TextureAtlasLayout.BuildRgba(new[] { MakeTile("a") });
        int p = Px(1, 1, 0, 0);
        rgba[p] = rgba[p + 1] = rgba[p + 2] = (byte)input;
        rgba[p + 3] = 200;
        byte[] scaled = TextureAtlasLayout.ScaleArtCellsForGain(rgba, 1);
        Assert.Equal(expected, scaled[p]);
        Assert.Equal(expected, scaled[p + 1]);
        Assert.Equal(expected, scaled[p + 2]);
    }

    [Fact]
    public void ScaleArtCellsForGain_KeepsAlphaAndNonArtCells()
    {
        byte[] rgba = TextureAtlasLayout.BuildRgba(new[] { MakeTile("a") });
        byte[] scaled = TextureAtlasLayout.ScaleArtCellsForGain(rgba, 1);
        for (int cell = 0; cell < 16; cell++)
            for (int y = 0; y < Tile; y++)
                for (int x = 0; x < Tile; x++)
                {
                    int p = Px(cell % 4, cell / 4, x, y);
                    Assert.Equal(rgba[p + 3], scaled[p + 3]);
                    if (cell == 5) continue;
                    for (int c = 0; c < 3; c++)
                        Assert.Equal(rgba[p + c], scaled[p + c]);
                }
    }

    [Fact]
    public void ScaleArtCellsForGain_DoesNotModifyInput()
    {
        byte[] rgba = TextureAtlasLayout.BuildRgba(new[] { MakeTile("a") });
        byte[] copy = (byte[])rgba.Clone();
        TextureAtlasLayout.ScaleArtCellsForGain(rgba, 1);
        Assert.Equal(copy, rgba);
    }

    [Fact]
    public void ScaleArtCellsForGain_Invalid_Throws()
    {
        byte[] rgba = TextureAtlasLayout.BuildRgba(None);
        Assert.Throws<ArgumentException>(() => TextureAtlasLayout.ScaleArtCellsForGain(new byte[100], 1));
        Assert.Throws<ArgumentException>(() => TextureAtlasLayout.ScaleArtCellsForGain(rgba, 12));
        Assert.Throws<ArgumentException>(() => TextureAtlasLayout.ScaleArtCellsForGain(rgba, -1));
    }
}
