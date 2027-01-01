using SandBox.Core;
using SandBox.Core.Art;
using Xunit;

namespace Core.Tests;

public class Issue171ArtCountTests : ModWorkerTempMod
{
    // ---- #171 項目 1: 3 面すべて絵のとき、使われない texture は絵の升を数えない（絵 3 つの新規ブロックが入る）
    [Fact]
    public void Issue171_ThreeFaceArtBlock_IsAcceptedWhenPlainTextureIsUnused()
    {
        var reg = new BlockRegistry();
        var color = new Color32(1, 2, 3);
        for (var i = 0; i < TextureAtlasLayout.ArtCapacity - 3; i++)
            reg.Register(new BlockDefinition($"m:a{i}", true, color, Texture: $"art:p{i}"));

        var three = new BlockDefinition("m:three", true, color, Texture: "art:ghost",
            Faces: new BlockFaceTextures("art:a", "art:b", "art:c"));
        reg.Register(three);
        Assert.True(reg.TryIdOf("m:three", out _));
    }
}
