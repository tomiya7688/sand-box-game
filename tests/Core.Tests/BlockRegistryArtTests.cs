using SandBox.Core;
using Xunit;

namespace Core.Tests;

// ブロックの絵の名前表（BlockRegistry.ArtTextureNames）と、絵の升の上限を守る。
public class BlockRegistryArtTests
{
    [Theory]
    [InlineData("art:a", true)]
    [InlineData(null, false)]
    [InlineData("speckle", false)]
    public void IsArtTexture_ReturnsExpected(string? texture, bool expected)
    {
        var def = new BlockDefinition("base:test", true, new Color32(0, 0, 0), Texture: texture);
        Assert.Equal(expected, def.IsArtTexture);
    }

    [Fact]
    public void ArtTextureNames_FreshRegistry_IsEmpty()
    {
        var reg = new BlockRegistry();
        Assert.Empty(reg.ArtTextureNames);
    }

    [Fact]
    public void ArtTextureNames_FirstRegistrationOrderWithoutDuplicates()
    {
        var reg = new BlockRegistry();
        reg.Register(new BlockDefinition("base:b1", true, new Color32(0, 0, 0), Texture: "art:b"));
        reg.Register(new BlockDefinition("base:s1", true, new Color32(0, 0, 0), Texture: "speckle"));
        reg.Register(new BlockDefinition("base:n1", true, new Color32(0, 0, 0), Texture: null));
        reg.Register(new BlockDefinition("base:a1", true, new Color32(0, 0, 0), Texture: "art:a"));
        reg.Register(new BlockDefinition("base:b2", true, new Color32(0, 0, 0), Texture: "art:b"));

        Assert.Equal(new[] { "b", "a" }, reg.ArtTextureNames);
    }

    [Fact]
    public void ArtTextureNames_InvalidArtName_NotListed()
    {
        var reg = new BlockRegistry();
        reg.Register(new BlockDefinition("base:bad", true, new Color32(0, 0, 0), Texture: "art:Bad"));

        Assert.Empty(reg.ArtTextureNames);
    }

    [Fact]
    public void Register_TwelfthDistinctArtName_ThrowsAndDoesNotRegister()
    {
        var reg = new BlockRegistry();
        int capacity = TextureAtlasLayout.ArtCapacity;
        for (int i = 0; i < capacity; i++)
            reg.Register(new BlockDefinition($"base:art{i}", true, new Color32(0, 0, 0), Texture: $"art:n{i}"));
        int before = reg.Count;

        Assert.Throws<InvalidOperationException>(() =>
            reg.Register(new BlockDefinition("base:overflow", true, new Color32(0, 0, 0), Texture: "art:extra")));

        Assert.Equal(before, reg.Count);
        Assert.Equal(capacity, reg.ArtTextureNames.Count);
    }

    [Fact]
    public void Register_SameArtNameAgain_IsAllowedAtCapacity()
    {
        var reg = new BlockRegistry();
        int capacity = TextureAtlasLayout.ArtCapacity;
        for (int i = 0; i < capacity; i++)
            reg.Register(new BlockDefinition($"base:art{i}", true, new Color32(0, 0, 0), Texture: $"art:n{i}"));

        // 既に表にある名前（最後の 1 個）は、上限に達していても別のブロックで使える。
        reg.Register(new BlockDefinition("base:again", true, new Color32(0, 0, 0),
            Texture: $"art:n{capacity - 1}"));

        Assert.Equal(capacity, reg.ArtTextureNames.Count);
    }
}
