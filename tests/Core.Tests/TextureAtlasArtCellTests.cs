using SandBox.Core;

namespace Core.Tests;

// atlas の絵のセル（模様の後ろの升）の番号と UV を守る。
// 升の数は 4 × 4 から模様 5 個を引いた 11 個（仕様書 §8）。
public class TextureAtlasArtCellTests
{
    [Theory]
    [InlineData("art:stone2", true)]
    [InlineData("art:a", true)]
    [InlineData("art:a_1", true)]
    [InlineData("art:", false)]
    [InlineData("art:Stone", false)]
    [InlineData("art:../x", false)]
    [InlineData("speckle", false)]
    [InlineData("ART:x", false)]
    [InlineData(null, false)]
    public void IsArt_ReturnsExpected(string? texture, bool expected)
    {
        Assert.Equal(expected, TextureAtlasLayout.IsArt(texture));
    }

    [Fact]
    public void ArtCapacity_Is11()
    {
        Assert.Equal(11, TextureAtlasLayout.ArtCapacity);
    }

    [Theory]
    [InlineData("speckle", 0)]
    [InlineData("grain", 1)]
    [InlineData("blocks", 2)]
    [InlineData("leafy", 3)]
    [InlineData("flat", 4)]
    public void CellIndexFor_Pattern_EqualsCellIndex(string pattern, int expected)
    {
        Assert.Equal(expected, TextureAtlasLayout.CellIndexFor(pattern, new[] { "a" }));
        Assert.Equal(TextureAtlasLayout.CellIndex(pattern), TextureAtlasLayout.CellIndexFor(pattern, new[] { "a" }));
    }

    [Fact]
    public void CellIndexFor_ArtFirstAndSecond()
    {
        Assert.Equal(5, TextureAtlasLayout.CellIndexFor("art:stone2", new[] { "stone2" }));
        Assert.Equal(6, TextureAtlasLayout.CellIndexFor("art:b", new[] { "a", "b" }));
    }

    [Fact]
    public void CellIndexFor_EleventhArt_Is15()
    {
        var names = Enumerable.Range(1, 11).Select(i => $"n{i}").ToArray();
        Assert.Equal(15, TextureAtlasLayout.CellIndexFor("art:n11", names));
    }

    public static IEnumerable<object?[]> InvalidCellIndexCases()
    {
        yield return new object?[] { "art:b", new[] { "a" } };
        yield return new object?[] { "art:a", Array.Empty<string>() };
        yield return new object?[] { "bogus", new[] { "a" } };
        yield return new object?[] { "art:", new[] { "a" } };
        yield return new object?[] { null, new[] { "a" } };
    }

    [Theory]
    [MemberData(nameof(InvalidCellIndexCases))]
    public void CellIndexFor_Invalid_Throws(string? texture, string[] names)
    {
        Assert.Throws<ArgumentException>(() => TextureAtlasLayout.CellIndexFor(texture!, names));
    }

    [Fact]
    public void CellIndexFor_MoreThanCapacityNames_Throws()
    {
        var names = Enumerable.Range(1, 12).Select(i => $"n{i}").ToArray();
        Assert.Throws<ArgumentException>(() => TextureAtlasLayout.CellIndexFor("art:n1", names));
    }

    [Fact]
    public void CellUvFor_ArtCell5Corners()
    {
        Assert.Equal(new Vec2(0.251953125f, 0.251953125f), TextureAtlasLayout.CellUvFor("art:a", new[] { "a" }, 0, 0));
        Assert.Equal(new Vec2(0.498046875f, 0.498046875f), TextureAtlasLayout.CellUvFor("art:a", new[] { "a" }, 1, 1));
    }

    [Fact]
    public void CellUvFor_Cell15Corners()
    {
        var names = Enumerable.Range(1, 11).Select(i => $"n{i}").ToArray();
        Assert.Equal(new Vec2(0.751953125f, 0.751953125f), TextureAtlasLayout.CellUvFor("art:n11", names, 0, 0));
        Assert.Equal(new Vec2(0.998046875f, 0.998046875f), TextureAtlasLayout.CellUvFor("art:n11", names, 1, 1));
    }

    [Fact]
    public void CellUvFor_Pattern_EqualsCellUv()
    {
        Assert.Equal(TextureAtlasLayout.CellUv("grain", 0.3f, 0.7f),
            TextureAtlasLayout.CellUvFor("grain", new[] { "a" }, 0.3f, 0.7f));
    }

    [Fact]
    public void CellUvFor_AllArtCells_StayInsideTheirCell()
    {
        var names = Enumerable.Range(1, TextureAtlasLayout.ArtCapacity).Select(i => $"n{i}").ToArray();
        float[] samples = { 0f, 0.5f, 1f };

        for (int i = 0; i < names.Length; i++)
        {
            int col = (5 + i) % TextureAtlasLayout.Columns;
            int row = (5 + i) / TextureAtlasLayout.Columns;
            float left = col / 4f, right = (col + 1) / 4f;
            float top = row / 4f, bottom = (row + 1) / 4f;

            foreach (float u in samples)
            {
                foreach (float v in samples)
                {
                    Vec2 uv = TextureAtlasLayout.CellUvFor("art:" + names[i], names, u, v);
                    Assert.InRange(uv.X, left, right);
                    Assert.InRange(uv.Y, top, bottom);
                    Assert.InRange(uv.X, 0f, 1f);
                    Assert.InRange(uv.Y, 0f, 1f);
                }
            }
        }
    }

    [Fact]
    public void CellUvFor_OutOfRange_Throws()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => TextureAtlasLayout.CellUvFor("art:a", new[] { "a" }, -0.1f, 0.5f));
        Assert.Throws<ArgumentOutOfRangeException>(() => TextureAtlasLayout.CellUvFor("art:a", new[] { "a" }, 0.5f, 1.1f));
    }
}
