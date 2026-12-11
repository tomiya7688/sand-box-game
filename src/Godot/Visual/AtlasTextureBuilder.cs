using Godot;
using SandBox.Core;

namespace SandBox.GodotLayer;

/// <summary>Core が作った 1 画素 1 バイトの atlas を、Godot のテクスチャ（RGB8、ミップマップ付き）にする。</summary>
public static class AtlasTextureBuilder
{
    public static ImageTexture Build()
    {
        byte[] pixels = TextureAtlasLayout.BuildPixels();
        int size = TextureAtlasLayout.AtlasSize;

        // L8 ではなく RGB8 にする（Compatibility での L8 の見え方が未確認なため）。R=G=B に広げる。
        var rgb = new byte[size * size * 3];
        for (int i = 0; i < pixels.Length; i++)
        {
            rgb[i * 3] = pixels[i];
            rgb[i * 3 + 1] = pixels[i];
            rgb[i * 3 + 2] = pixels[i];
        }

        var image = Image.CreateFromData(size, size, false, Image.Format.Rgb8, rgb);
        image.GenerateMipmaps();
        return ImageTexture.CreateFromImage(image);
    }
}
