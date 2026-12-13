using SandBox.Core.Art;

namespace Core.Tests;

// ArtNames（名前の検証とパスの組み立て）を守る。名前の規則は仕様書 §7 の正規表現が根拠。
public class ArtNamesTests
{
    [Theory]
    [InlineData("a")]
    [InlineData("stone2")]
    [InlineData("dirt_top")]
    [InlineData("a_")]
    [InlineData("a0")]
    [InlineData("z9_z")]
    public void IsValid_Valid_ReturnsTrue(string name)
    {
        Assert.True(ArtNames.IsValid(name));
    }

    // 末尾の改行・全角・区切り・NUL を含むものを拒否する（正規表現の $ に頼らない検証の確認）。
    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("Stone")]
    [InlineData("2stone")]
    [InlineData("_x")]
    [InlineData("a b")]
    [InlineData("a-b")]
    [InlineData("a.b")]
    [InlineData("..")]
    [InlineData("../a")]
    [InlineData("a/b")]
    [InlineData("a\\b")]
    [InlineData("stone\n")]
    [InlineData("a\u0000b")]
    [InlineData("ａｂ")]
    [InlineData(" a")]
    [InlineData("é")]
    [InlineData("a:b")]
    public void IsValid_Invalid_ReturnsFalse(string? name)
    {
        Assert.False(ArtNames.IsValid(name));
    }

    [Fact]
    public void IsValid_LengthBoundary_32Ok33Rejected()
    {
        Assert.True(ArtNames.IsValid(new string('a', 32)));
        Assert.False(ArtNames.IsValid(new string('a', 33)));
    }

    [Fact]
    public void PngPath_BuildsRelativePath()
    {
        Assert.Equal("mods/base/textures/stone2.png", ArtNames.PngPath("stone2"));
    }

    [Fact]
    public void JsonPath_BuildsRelativePath()
    {
        Assert.Equal("mods/base/textures/stone2.art.json", ArtNames.JsonPath("stone2"));
    }

    [Theory]
    [InlineData("../x")]
    [InlineData("")]
    [InlineData("A")]
    public void Paths_InvalidName_Throw(string name)
    {
        Assert.Throws<ArgumentException>(() => ArtNames.PngPath(name));
        Assert.Throws<ArgumentException>(() => ArtNames.JsonPath(name));
    }
}
