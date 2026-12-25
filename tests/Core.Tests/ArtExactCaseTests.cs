using SandBox.Core;
using Xunit;

namespace Core.Tests;

// #171: 3 面すべてが絵のブロックでは Texture は描画に使われないので、絵の升を数えない。
public class ArtExactCaseTests
{
    [Fact]
    public void Register_ThreeArtFacesWithTexture_FitsWhenThreeCellsRemain()
    {
        var reg = new BlockRegistry();
        int capacity = TextureAtlasLayout.ArtCapacity;
        int used = capacity - 3;
        for (int i = 0; i < used; i++)
            reg.Register(new BlockDefinition($"base:art{i}", true, new Color32(0, 0, 0), Texture: $"art:n{i}"));

        // 3 面すべてが絵（a, b, c は新規）。Texture の "ghost" は描画に使われないので升を取らない。
        var faced = new BlockDefinition("base:faced", true, new Color32(0, 0, 0),
            Texture: "art:ghost",
            Faces: new BlockFaceTextures("art:a", "art:b", "art:c"));

        reg.Register(faced);

        Assert.Equal(used + 3, reg.ArtTextureNames.Count);
        Assert.Equal(new[] { "a", "b", "c" }, reg.ArtTextureNames.Skip(used));
        Assert.DoesNotContain("ghost", reg.ArtTextureNames);
        Assert.True(reg.TryIdOf("base:faced", out _));
    }
}
