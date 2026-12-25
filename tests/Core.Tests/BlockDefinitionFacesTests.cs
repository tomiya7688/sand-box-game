using System.Linq;
using SandBox.Core;
using Xunit;

namespace Core.Tests;

// BlockDefinition の面ごとの texture（Faces）と、面から texture を引くメソッド。
public class BlockDefinitionFacesTests
{
    private static BlockDefinition Def(string? texture = null, BlockFaceTextures? faces = null) =>
        new BlockDefinition("t:b", true, new Color32(1, 2, 3), Texture: texture, Faces: faces);

    [Fact]
    public void TextureFor_NoFaces_UsesTextureThenDefault()
    {
        var grain = Def(texture: "grain");
        foreach (var face in new[] { BlockFace.Top, BlockFace.Side, BlockFace.Bottom })
            Assert.Equal("grain", grain.TextureFor(face));

        var plain = Def(texture: null);
        foreach (var face in new[] { BlockFace.Top, BlockFace.Side, BlockFace.Bottom })
            Assert.Equal(TextureAtlasLayout.DefaultPattern, plain.TextureFor(face));
    }

    [Fact]
    public void TextureFor_Faces_OverridesPerFace()
    {
        var def = Def(texture: "grain", faces: new BlockFaceTextures("art:a", null, "art:c"));
        Assert.Equal("art:a", def.TextureFor(BlockFace.Top));
        Assert.Equal("grain", def.TextureFor(BlockFace.Side));
        Assert.Equal("art:c", def.TextureFor(BlockFace.Bottom));
    }

    [Fact]
    public void IsArtFor_PerFace()
    {
        var def = Def(texture: "grain", faces: new BlockFaceTextures("art:a", null, "art:c"));
        Assert.True(def.IsArtFor(BlockFace.Top));
        Assert.False(def.IsArtFor(BlockFace.Side));
        Assert.True(def.IsArtFor(BlockFace.Bottom));

        var bad = Def(faces: new BlockFaceTextures(null, null, "art:Bad"));
        Assert.False(bad.IsArtFor(BlockFace.Bottom));
    }

    [Fact]
    public void ArtNamesUsed_DistinctInOrder()
    {
        // 3 面が揃っているので texture（art:z）は描画に使われず、絵の名前に数えない（#171）。
        var def = Def(texture: "art:z", faces: new BlockFaceTextures("art:a", "art:b", "art:a"));
        Assert.Equal(new[] { "a", "b" }, def.ArtNamesUsed().ToArray());
    }

    [Fact]
    public void ArtNamesUsed_ExcludesInvalidAndPatternNames()
    {
        var def = Def(texture: "grain", faces: new BlockFaceTextures("art:a", "art:Bad", "grain"));
        var names = def.ArtNamesUsed().ToArray();
        Assert.Equal(new[] { "a" }, names);
        Assert.DoesNotContain("Bad", names);
        Assert.DoesNotContain("grain", names);

        var badTexture = Def(texture: "art:Bad", faces: new BlockFaceTextures("art:a", null, null));
        Assert.Equal(new[] { "a" }, badTexture.ArtNamesUsed().ToArray());
    }

    [Fact]
    public void IsArtTexture_StillMeansSingleTexture()
    {
        var def = Def(texture: null, faces: new BlockFaceTextures("art:a", "art:b", "art:c"));
        Assert.False(def.IsArtTexture);
    }
}
