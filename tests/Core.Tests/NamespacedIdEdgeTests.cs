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

    // #150: default(NamespacedId) は検証を通らない値（null の名前空間と名前）。":" を返さず例外にする
    [Fact]
    public void ToString_on_default_throws_instead_of_returning_colon()
    {
        var id = default(NamespacedId);
        Assert.Throws<InvalidOperationException>(() => id.ToString());
    }

    [Fact]
    public void Default_is_not_a_valid_id_and_parsed_ids_still_print()
    {
        Assert.True(NamespacedId.TryParse("base:stone", out var parsed));
        Assert.Equal("base:stone", parsed.ToString());
    }
}
