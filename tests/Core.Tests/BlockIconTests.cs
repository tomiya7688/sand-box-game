using System;
using System.Linq;
using SandBox.Core;
using Xunit;

namespace Core.Tests;

public class BlockIconTests
{
    private static byte[] Atlas(Func<int, int, (byte R, byte G, byte B, byte A)> pixel)
    {
        var rgba = new byte[TextureAtlasLayout.AtlasSize * TextureAtlasLayout.AtlasSize * 4];
        for (int y = 0; y < TextureAtlasLayout.AtlasSize; y++)
            for (int x = 0; x < TextureAtlasLayout.AtlasSize; x++)
            {
                var (r, g, b, a) = pixel(x, y);
                int i = (y * TextureAtlasLayout.AtlasSize + x) * 4;
                rgba[i] = r; rgba[i + 1] = g; rgba[i + 2] = b; rgba[i + 3] = a;
            }
        return rgba;
    }

    private static (byte, byte, byte, byte) PixelAt(byte[] icon, int x, int y)
    {
        int i = (y * BlockIcon.Size + x) * 4;
        return (icon[i], icon[i + 1], icon[i + 2], icon[i + 3]);
    }

    [Fact]
    public void TextureOf_UsesTheSideFace_ThenTheTextureThenTheDefault()
    {
        var withSide = new BlockDefinition("base:a", true, default, Texture: "grain", Faces: new BlockFaceTextures("flat", "blocks", "flat"));
        Assert.Equal("blocks", BlockIcon.TextureOf(withSide));
        var plain = new BlockDefinition("base:b", true, default, Texture: "grain");
        Assert.Equal("grain", BlockIcon.TextureOf(plain));
        var none = new BlockDefinition("base:c", true, default);
        Assert.Equal(TextureAtlasLayout.DefaultPattern, BlockIcon.TextureOf(none));
    }

    [Fact]
    public void Rgba_IsTheBlocksCellAtTileSize()
    {
        var def = new BlockDefinition("base:stone", true, new Color32(255, 255, 255), Texture: "speckle");
        var icon = BlockIcon.Rgba(Atlas((_, _) => (10, 10, 10, 255)), def, Array.Empty<string>());
        Assert.Equal(BlockIcon.Size * BlockIcon.Size * 4, icon.Length);
    }

    [Fact]
    public void Rgba_TintsAProceduralPatternWithTheBlockColor_LikeTheMesh()
    {
        // 模様の乗数は byte 232 で 1.0（Gain 付き）。白の面は ほぼ 255、色の面は色に近い値になる（メッシュと同じ掛け方）
        var grey = (byte)232;
        var atlas = Atlas((x, y) => (grey, grey, grey, 255));
        var def = new BlockDefinition("base:wood", true, new Color32(200, 100, 50), Texture: "speckle");
        var icon = BlockIcon.Rgba(atlas, def, Array.Empty<string>());
        var (r, g, b, a) = PixelAt(icon, 0, 0);
        Assert.InRange(r, 199, 201);
        Assert.InRange(g, 99, 101);
        Assert.InRange(b, 49, 51);
        Assert.Equal(255, a);
    }

    [Fact]
    public void Rgba_ArtIsShownAsItIs_WithoutTheBlockColor()
    {
        // 絵は頂点色が白（ChunkMesher の ArtWhite）なので、絵の色をそのまま出す
        var names = new[] { "hole" };
        var cell = TextureAtlasLayout.CellIndexFor("art:hole", names);
        int col = cell % TextureAtlasLayout.Columns, row = cell / TextureAtlasLayout.Columns;
        var atlas = Atlas((x, y) =>
        {
            int cx = x - col * TextureAtlasLayout.TileSize, cy = y - row * TextureAtlasLayout.TileSize;
            bool inCell = cx >= 0 && cy >= 0 && cx < TextureAtlasLayout.TileSize && cy < TextureAtlasLayout.TileSize;
            return inCell ? ((byte)40, (byte)180, (byte)90, (byte)255) : ((byte)0, (byte)0, (byte)0, (byte)255);
        });
        var def = new BlockDefinition("arttest:hole", true, new Color32(10, 10, 10), Texture: "art:hole");
        var icon = BlockIcon.Rgba(atlas, def, names);
        Assert.Equal((40, 180, 90, 255), PixelAt(icon, 5, 5));
    }

    [Fact]
    public void Rgba_RejectsAnAtlasOfTheWrongSize()
    {
        var def = new BlockDefinition("base:stone", true, default);
        Assert.Throws<ArgumentException>(() => BlockIcon.Rgba(new byte[16], def, Array.Empty<string>()));
    }
}
