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

    public static ImageTexture Build(IReadOnlyList<ArtTile> arts) => FromRgba(TextureAtlasLayout.BuildRgba(arts), arts.Count);

    /// <summary>
    /// BuildRgba の結果（Gain を掛ける前）から材質用のテクスチャを作る。元の配列は変えない（アイテムバーの絵にも使うため）。
    /// </summary>
    public static ImageTexture FromRgba(byte[] unscaledRgba, int artCount)
    {
        // 材質の AlbedoColor に Gain(1.10) が掛かるので、絵のセルだけ割り戻して明るくならないようにする
        byte[] rgba = TextureAtlasLayout.ScaleArtCellsForGain(unscaledRgba, artCount);
        int size = TextureAtlasLayout.AtlasSize;

        var image = Image.CreateFromData(size, size, false, Image.Format.Rgba8, rgba);
        image.GenerateMipmaps();
        return ImageTexture.CreateFromImage(image);
    }
}
