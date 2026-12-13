using SandBox.Core.Art;

namespace Core.Tests;

// ArtNames.DescribeProblem（名前の日本語の理由文）を守る。判定は IsValid と食い違ってはいけない。
public class ArtNamesDescribeTests
{
    [Theory]
    [InlineData("a")]
    [InlineData("stone_2")]
    [InlineData("aaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaa")]
    public void DescribeProblem_Valid_ReturnsNull(string name)
    {
        Assert.True(ArtNames.IsValid(name));
        Assert.Null(ArtNames.DescribeProblem(name));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("Stone")]
    [InlineData("2a")]
    [InlineData("a-b")]
    [InlineData("../x")]
    [InlineData("aaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaa")]
    public void DescribeProblem_Invalid_ReturnsText(string? name)
    {
        Assert.False(ArtNames.IsValid(name));
        string? text = ArtNames.DescribeProblem(name);
        Assert.False(string.IsNullOrEmpty(text));
    }
}
