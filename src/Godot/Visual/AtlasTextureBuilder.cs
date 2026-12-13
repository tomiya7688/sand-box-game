using System;
using System.Collections.Generic;
using Godot;
using SandBox.Core;
using SandBox.Core.Art;

namespace SandBox.GodotLayer;

/// <summary>Core が作った RGBA の atlas（模様 + 絵）を、Godot のテクスチャ（RGBA8、ミップマップ付き）にする。</summary>
public static class AtlasTextureBuilder
{
    public static ImageTexture Build() => Build(Array.Empty<ArtTile>());

    public static ImageTexture Build(IReadOnlyList<ArtTile> arts)
    {
        byte[] rgba = TextureAtlasLayout.BuildRgba(arts);
        // 材質の AlbedoColor に Gain(1.10) が掛かるので、絵のセルだけ割り戻して明るくならないようにする
        rgba = TextureAtlasLayout.ScaleArtCellsForGain(rgba, arts.Count);
        int size = TextureAtlasLayout.AtlasSize;

        var image = Image.CreateFromData(size, size, false, Image.Format.Rgba8, rgba);
        image.GenerateMipmaps();
        return ImageTexture.CreateFromImage(image);
    }
}
