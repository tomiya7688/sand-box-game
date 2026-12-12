using SandBox.Core;
using Xunit;

namespace Core.Tests;

public class StructureNamesTests
{
    [Theory]
    [InlineData("hut")]
    [InlineData("a-b_c1")]
    [InlineData("aaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaa")] // 32 文字
    public void IsValidName_Accepts(string name)
    {
        Assert.True(StructureNames.IsValidName(name));
    }

    [Theory]
    [InlineData("")]
    [InlineData("A")]
    [InlineData("a/b")]
    [InlineData("..")]
    [InlineData("a.b")]
    [InlineData("aaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaa")] // 33 文字
    public void IsValidName_Rejects(string name)
    {
        Assert.False(StructureNames.IsValidName(name));
    }

    [Fact]
    public void UserId_AddsPrefix()
    {
        Assert.Equal("user:hut", StructureNames.UserId("hut"));
    }

    [Fact]
    public void AutoName_UsesTimestamp()
    {
        Assert.Equal("structure-20261212-093005", StructureNames.AutoName(new DateTime(2026, 12, 12, 9, 30, 5)));
    }
}
