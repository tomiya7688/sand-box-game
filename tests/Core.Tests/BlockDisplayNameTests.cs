using SandBox.Core;
using Xunit;

namespace Core.Tests;

public class BlockDisplayNameTests
{
    [Fact]
    public void Choose_WithDisplayName_ReturnsDisplayName()
    {
        Assert.Equal("石", BlockDisplayName.Choose("石", "base:stone"));
    }

    [Fact]
    public void Choose_NullDisplayName_FallsBackToId()
    {
        Assert.Equal("base:stone", BlockDisplayName.Choose(null, "base:stone"));
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    public void Choose_BlankDisplayName_FallsBackToId(string blank)
    {
        Assert.Equal("base:stone", BlockDisplayName.Choose(blank, "base:stone"));
    }

    [Fact]
    public void Choose_SurroundingSpaces_AreTrimmed()
    {
        Assert.Equal("石", BlockDisplayName.Choose("  石 ", "base:stone"));
    }

    [Fact]
    public void BlockJson_NameKey_IsKeptAsDisplayName()
    {
        const string json = "{\"id\":\"base:stone\",\"color\":[1,2,3],\"name\":\"石\"}";
        var def = BlockJson.Parse(json, out var error);
        Assert.NotNull(def);
        Assert.Equal("", error);
        Assert.Equal("石", def!.DisplayName);
    }

    [Fact]
    public void BlockJson_NoNameKey_DisplayNameIsNull()
    {
        const string json = "{\"id\":\"base:stone\",\"color\":[1,2,3]}";
        var def = BlockJson.Parse(json, out _);
        Assert.NotNull(def);
        Assert.Null(def!.DisplayName);
    }

    [Fact]
    public void BlockJson_NonStringName_IsRejected()
    {
        const string json = "{\"id\":\"base:stone\",\"color\":[1,2,3],\"name\":5}";
        var def = BlockJson.Parse(json, out var error);
        Assert.Null(def);
        Assert.Contains("name", error);
    }
}
