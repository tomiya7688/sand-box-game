using SandBox.Core;
using Xunit;

namespace Core.Tests;

// 面ごとの絵（BlockDefinition.Faces）の名前が、登録簿の名前表へ全面ぶん入り、升の上限を全か無かで守る。
public class BlockRegistryFacesTests
{
    private static BlockDefinition Faced(string name, BlockFaceTextures faces, string? texture = null) =>
        new(name, true, new Color32(0, 0, 0), Texture: texture, Faces: faces);

    private static BlockDefinition Plain(string name, string? texture) =>
        new(name, true, new Color32(0, 0, 0), Texture: texture);

    [Fact]
    public void ArtTextureNames_FaceNames_ListedInFirstRegistrationOrder()
    {
        var reg = new BlockRegistry();
        reg.Register(Faced("base:grass", new BlockFaceTextures("art:t", "art:s", "art:d")));

        Assert.Equal(new[] { "t", "s", "d" }, reg.ArtTextureNames);

        // 既に名前表にある "s" を Texture に使うブロックを足しても、増えない。
        reg.Register(Plain("base:again", "art:s"));

        Assert.Equal(new[] { "t", "s", "d" }, reg.ArtTextureNames);
    }

    [Fact]
    public void ArtTextureNames_FacesAndTexture_Combined()
    {
        var reg = new BlockRegistry();
        reg.Register(Faced("base:mixed", new BlockFaceTextures("art:a", null, null), texture: "art:z"));

        // Top → Side → Bottom → Texture の順。
        Assert.Equal(new[] { "a", "z" }, reg.ArtTextureNames);
    }

    [Fact]
    public void Register_FacesExceedCapacity_ThrowsAndRegistersNothing()
    {
        var reg = new BlockRegistry();
        for (int i = 0; i < 10; i++)
            reg.Register(Plain($"base:n{i}", $"art:n{i}"));
        int before = reg.Count;

        // 1 個なら入る（10 + 1 = 11）が、新規 3 個は入らない（10 + 3 > 11）。全か無か。
        Assert.Throws<InvalidOperationException>(() =>
            reg.Register(Faced("base:overflow", new BlockFaceTextures("art:x1", "art:x2", "art:x3"))));

        Assert.Equal(before, reg.Count);
        Assert.Equal(10, reg.ArtTextureNames.Count);
        Assert.False(reg.TryIdOf("base:overflow", out _));
    }

    [Fact]
    public void Register_FacesExactlyFillCapacity_Succeeds()
    {
        var reg = new BlockRegistry();
        for (int i = 0; i < 8; i++)
            reg.Register(Plain($"base:n{i}", $"art:n{i}"));

        reg.Register(Faced("base:full", new BlockFaceTextures("art:x", "art:y", "art:w")));

        Assert.Equal(11, reg.ArtTextureNames.Count);
    }

    [Fact]
    public void Register_FacesReusingExistingNames_DoesNotCountTwice()
    {
        var reg = new BlockRegistry();
        for (int i = 0; i < TextureAtlasLayout.ArtCapacity; i++)
            reg.Register(Plain($"base:n{i}", $"art:n{i}"));

        // 満杯でも、既存の名前だけを使う Faces は成功する。
        reg.Register(Faced("base:reuse", new BlockFaceTextures("art:n0", "art:n1", "art:n2")));

        Assert.Equal(TextureAtlasLayout.ArtCapacity, reg.ArtTextureNames.Count);
    }
}
