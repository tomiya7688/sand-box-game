using Godot;
using SandBox.Core;

namespace SandBox.GodotLayer;

/// <summary>ブロック共通の材質。頂点色に atlas の模様を掛ける。</summary>
public static class BlockMaterialFactory
{
    public static StandardMaterial3D Create(Texture2D atlas)
    {
        // 模様の乗数 Gain を byte 255 に収めた分を、アルベド色で戻す
        float g = (float)ProceduralTile.Gain;
        return new StandardMaterial3D
        {
            VertexColorUseAsAlbedo = true,
            AlbedoTexture = atlas,
            AlbedoColor = new Color(g, g, g),
            TextureFilter = BaseMaterial3D.TextureFilterEnum.NearestWithMipmaps,
            TextureRepeat = false,
        };
    }
}
