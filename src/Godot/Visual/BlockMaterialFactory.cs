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
            // 絵の透明ピクセル（アルファ < 0.5）を切り抜く。ブレンドと違い描画順の整列が要らない
            // 乗数セルと不透明な絵はアルファ 255 なので見た目は変わらない
            Transparency = BaseMaterial3D.TransparencyEnum.AlphaScissor,
            AlphaScissorThreshold = 0.5f,
        };
    }
}
