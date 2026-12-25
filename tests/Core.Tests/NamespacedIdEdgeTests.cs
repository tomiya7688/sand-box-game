using SandBox.Core;
using Xunit;

namespace Core.Tests;

public class NamespacedIdEdgeTests
{
    [Theory]
    [InlineData("Base:stone")]
    [InlineData("base:Stone")]
    [InlineData("BASE:STONE")]
    public void TryParse_UppercaseLetters_ReturnsFalse(string text)
    {
        Assert.False(NamespacedId.TryParse(text, out _));
    }

    [Theory]
    [InlineData(" base:stone")]
    [InlineData("base:stone ")]
    [InlineData("base :stone")]
    [InlineData("base: stone")]
    [InlineData("base:\tstone")]
    [InlineData("base:stone\n")]
    public void TryParse_Whitespace_ReturnsFalse(string text)
    {
        Assert.False(NamespacedId.TryParse(text, out _));
    }

    [Fact]
    public void TryParse_EmptyNamespace_ReturnsFalse()
    {
        Assert.False(NamespacedId.TryParse(":stone", out _));
    }

    [Fact]
    public void TryParse_EmptyName_ReturnsFalse()
    {
        Assert.False(NamespacedId.TryParse("base:", out _));
    }

    [Fact]
    public void TryParse_SecondColon_ReturnsFalse()
    {
        Assert.False(NamespacedId.TryParse("base:stone:x", out _));
    }

    [Fact]
    public void TryParse_DigitOnlyId_ReturnsTrueAndSplits()
    {
        Assert.True(NamespacedId.TryParse("123:456", out var id));
        Assert.Equal("123", id.Namespace);
        Assert.Equal("456", id.Name);
        Assert.Equal("123:456", id.ToString());
    }
}
