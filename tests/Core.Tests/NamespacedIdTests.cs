using SandBox.Core;
using Xunit;

namespace Core.Tests;

public class NamespacedIdTests
{
    [Theory]
    [InlineData("base:stone")]
    [InlineData("mymod:ruby_block2")]
    public void Parse_ValidIds_RoundTrip(string text)
    {
        var id = NamespacedId.Parse(text);
        Assert.Equal(text, id.ToString());
    }

    [Fact]
    public void Parse_SplitsNamespaceAndName()
    {
        var id = NamespacedId.Parse("mymod:ruby_block2");
        Assert.Equal("mymod", id.Namespace);
        Assert.Equal("ruby_block2", id.Name);
    }

    [Theory]
    [InlineData("stone")]
    [InlineData("Base:stone")]
    [InlineData("base:stone:x")]
    [InlineData("base:")]
    [InlineData("base:ston e")]
    [InlineData("base:stone\n")]
    [InlineData("")]
    [InlineData(null)]
    public void TryParse_Invalid_ReturnsFalse(string? text)
    {
        Assert.False(NamespacedId.TryParse(text, out _));
    }

    [Fact]
    public void Parse_Invalid_ThrowsFormatException()
    {
        Assert.Throws<FormatException>(() => NamespacedId.Parse("stone"));
    }

    [Fact]
    public void TryParse_Valid_ReturnsTrueAndId()
    {
        Assert.True(NamespacedId.TryParse("base:stone", out var id));
        Assert.Equal("base", id.Namespace);
        Assert.Equal("stone", id.Name);
    }
}
