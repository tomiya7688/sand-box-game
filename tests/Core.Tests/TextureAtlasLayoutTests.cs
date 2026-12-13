using SandBox.Core;
using Xunit;

namespace Core.Tests;

/// <summary>
/// TextureAtlasLayout（atlas の升目・UV・画素列）を確かめる。
/// 出典は docs/superpowers/plans の visual phase 3 計画（Task 2）。
/// </summary>
public class TextureAtlasLayoutTests
{
    [Theory]
    [InlineData("speckle", 0f, 0f, 0.001953125f, 0.001953125f)]
    [InlineData("speckle", 1f, 1f, 0.248046875f, 0.248046875f)]
    [InlineData("grain", 0f, 0f, 0.251953125f, 0.001953125f)]
    [InlineData("flat", 0f, 0f, 0.001953125f, 0.251953125f)]
    [InlineData("flat", 1f, 1f, 0.248046875f, 0.498046875f)]
    public void CellUv_MatchesFormula(string pattern, float u, float v, float expectedU, float expectedV)
    {
        var uv = TextureAtlasLayout.CellUv(pattern, u, v);
        Assert.Equal(expectedU, uv.X);
        Assert.Equal(expectedV, uv.Y);
    }

    [Theory]
    [InlineData(-0.1f, 0f)]
    [InlineData(0f, 1.1f)]
    public void CellUv_OutOfRange_Throws(float u, float v)
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => TextureAtlasLayout.CellUv("speckle", u, v));
    }

    [Fact]
    public void CellIndex_UnknownPattern_Throws()
    {
        Assert.Throws<ArgumentException>(() => TextureAtlasLayout.CellIndex("marble"));
    }

    [Fact]
    public void CellUv_UnknownPattern_Throws()
    {
        Assert.Throws<ArgumentException>(() => TextureAtlasLayout.CellUv("marble", 0f, 0f));
    }

    [Theory]
    [InlineData("speckle", 0)]
    [InlineData("grain", 1)]
    [InlineData("blocks", 2)]
    [InlineData("leafy", 3)]
    [InlineData("flat", 4)]
    public void CellIndex_MatchesPatternOrder(string pattern, int expected)
    {
        Assert.Equal(expected, TextureAtlasLayout.CellIndex(pattern));
    }

    [Theory]
    [InlineData("speckle", true)]
    [InlineData("flat", true)]
    [InlineData("", false)]
    [InlineData("Speckle", false)]
    [InlineData(null, false)]
    public void IsKnown_ReportsPatternNames(string? pattern, bool expected)
    {
        Assert.Equal(expected, TextureAtlasLayout.IsKnown(pattern));
    }

    [Theory]
    [InlineData("speckle")]
    [InlineData("grain")]
    [InlineData("blocks")]
    [InlineData("leafy")]
    [InlineData("flat")]
    public void CellUv_CornersStayInsideCell(string pattern)
    {
        int index = TextureAtlasLayout.CellIndex(pattern);
        int col = index % TextureAtlasLayout.Columns;
        int row = index / TextureAtlasLayout.Columns;

        var min = TextureAtlasLayout.CellUv(pattern, 0f, 0f);
        var max = TextureAtlasLayout.CellUv(pattern, 1f, 1f);

        float size = TextureAtlasLayout.AtlasSize;
        float tile = TextureAtlasLayout.TileSize;
        Assert.InRange(min.X * size, col * tile, col * tile + tile);
        Assert.InRange(max.X * size, col * tile, col * tile + tile);
        Assert.InRange(min.Y * size, row * tile, row * tile + tile);
        Assert.InRange(max.Y * size, row * tile, row * tile + tile);
    }

    [Fact]
    public void BuildPixels_HasAtlasSizeSquared()
    {
        Assert.Equal(65536, TextureAtlasLayout.BuildPixels().Length);
    }

    [Theory]
    [InlineData("speckle")]
    [InlineData("grain")]
    [InlineData("blocks")]
    [InlineData("leafy")]
    [InlineData("flat")]
    public void BuildPixels_CellMatchesGenerate(string pattern)
    {
        var pixels = TextureAtlasLayout.BuildPixels();
        int index = TextureAtlasLayout.CellIndex(pattern);
        int col = index % TextureAtlasLayout.Columns;
        int row = index / TextureAtlasLayout.Columns;
        int size = TextureAtlasLayout.AtlasSize;
        int tile = TextureAtlasLayout.TileSize;

        // 模様は 16 画素で作り、4 倍の最近傍で 64 画素の升に置く
        int scale = TextureAtlasLayout.ProceduralScale;
        var expected = ProceduralTile.Generate(pattern, TextureAtlasLayout.AtlasSeed);
        for (int y = 0; y < tile; y++)
            for (int x = 0; x < tile; x++)
                Assert.Equal(expected[(y / scale) * ProceduralTile.Size + x / scale], pixels[(row * tile + y) * size + col * tile + x]);
    }

    [Fact]
    public void BuildPixels_UnusedCellIs232()
    {
        var pixels = TextureAtlasLayout.BuildPixels();
        int size = TextureAtlasLayout.AtlasSize;
        int tile = TextureAtlasLayout.TileSize;
        const int col = 3, row = 3;
        for (int y = 0; y < tile; y++)
            for (int x = 0; x < tile; x++)
                Assert.Equal((byte)232, pixels[(row * tile + y) * size + col * tile + x]);
    }
}
