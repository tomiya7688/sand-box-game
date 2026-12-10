using SandBox.Core;
using Xunit;

namespace Core.Tests;

public class ItemRegistryTests
{
    [Fact]
    public void Register_AssignsIdsInOrder_AndLooksUpByName()
    {
        var reg = new ItemRegistry();
        var a = reg.Register(new ItemDefinition("base:stone_item", 1));
        var b = reg.Register(new ItemDefinition("base:stick", null));
        Assert.Equal((ushort)0, a);
        Assert.Equal((ushort)1, b);
        Assert.Equal("base:stick", reg.Get(b).Name);
        Assert.Equal((ushort?)1, reg.Get(a).PlacesBlock);
        Assert.Null(reg.Get(b).PlacesBlock);
        Assert.True(reg.TryIdOf("base:stone_item", out var found) && found == a);
        Assert.Equal(b, reg.IdOf("base:stick"));
    }

    [Fact]
    public void Register_DuplicateName_Throws()
    {
        var reg = new ItemRegistry();
        reg.Register(new ItemDefinition("base:stick", null));
        Assert.Throws<InvalidOperationException>(() => reg.Register(new ItemDefinition("base:stick", null)));
    }

    [Fact]
    public void Lookup_Unknown_FailsAsExpected()
    {
        var reg = new ItemRegistry();
        Assert.False(reg.TryIdOf("base:none", out _));
        Assert.Throws<InvalidOperationException>(() => reg.IdOf("base:none"));
    }
}
