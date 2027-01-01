using SandBox.Core;
using Xunit;

namespace Core.Tests;

// Issue #171: 3 面（top・side・bottom）が絵で揃うと texture は描画に使われない。
// そのため、使われない texture の絵名は絵の升を数えず、残り 3 升で新しい 3 面の絵が入ること。
// 面の順（Top → Side → Bottom）は BlockRegistryFacesTests / BlockDefinitionFacesTests が確かめている。
// base:air の既定値（選択ブロックが 0 = base:air になる件）は Godot 側の PlayerController の話なので、ここでは扱わない。
public class Issue171FaceCapacityTests
{
    private static BlockDefinition Plain(string name, string? texture) =>
        new(name, true, new Color32(0, 0, 0), Texture: texture);

    [Fact]
    public void UnusedTextureWhenThreeFacesFull_DoesNotCountAgainstCapacity()
    {
        var reg = new BlockRegistry();
        // 升の残りがちょうど 3 になるまで絵で埋める。
        for (int i = 0; i < TextureAtlasLayout.ArtCapacity - 3; i++)
            reg.Register(Plain($"base:n{i}", $"art:n{i}"));

        // texture の art:ghost は 3 面が揃うので使われない。新しい 3 面の絵は残り 3 升に入る。
        var def = new BlockDefinition("base:faced", true, new Color32(0, 0, 0),
            Texture: "art:ghost",
            Faces: new BlockFaceTextures("art:a", "art:b", "art:c"));
        var id = reg.Register(def);

        Assert.Equal(reg.IdOf("base:faced"), id);
        Assert.Equal(TextureAtlasLayout.ArtCapacity, reg.ArtTextureNames.Count);
        Assert.Contains("a", reg.ArtTextureNames);
        Assert.Contains("b", reg.ArtTextureNames);
        Assert.Contains("c", reg.ArtTextureNames);
        Assert.DoesNotContain("ghost", reg.ArtTextureNames);
    }
}
