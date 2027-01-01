using Godot;
using SandBox.Core;

namespace SandBox.GodotLayer;

/// <summary>Core の <see cref="BlockIcon"/>（RGBA）を、アイテムバーの枠に出す Godot のテクスチャにする（#263）。</summary>
public static class BlockIconTexture
{
    public static ImageTexture Create(byte[] rgba)
    {
        var image = Image.CreateFromData(BlockIcon.Size, BlockIcon.Size, false, Image.Format.Rgba8, rgba);
        image.GenerateMipmaps();
        return ImageTexture.CreateFromImage(image);
    }
}
