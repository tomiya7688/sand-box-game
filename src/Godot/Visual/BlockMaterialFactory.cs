using Godot;
using SandBox.Core;

namespace SandBox.GodotLayer;

/// <summary>ブロック共通の材質。頂点色に atlas の模様を掛ける。</summary>
public static class BlockMaterialFactory
{
    /// <summary>半透明ブロックの不透明度。</summary>
    private const float TranslucentAlpha = 0.4f;

    /// <summary>固体の材質を複製して、後ろが透けるアルファ合成にする（深度は書かない）（#158）。</summary>
    public static StandardMaterial3D CreateTranslucent(StandardMaterial3D solid)
    {
        var material = (StandardMaterial3D)solid.Duplicate();
        material.Transparency = BaseMaterial3D.TransparencyEnum.Alpha;
        material.DepthDrawMode = BaseMaterial3D.DepthDrawModeEnum.Disabled;
        material.AlbedoColor = new Color(solid.AlbedoColor, TranslucentAlpha);
        return material;
    }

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
