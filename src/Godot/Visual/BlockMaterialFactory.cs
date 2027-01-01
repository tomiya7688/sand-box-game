using Godot;
using SandBox.Core;

namespace SandBox.GodotLayer;

/// <summary>ブロック共通の材質。頂点色に atlas の模様を掛ける。</summary>
public static class BlockMaterialFactory
{
    /// <summary>半透明ブロックの不透明度。</summary>
    private const float TranslucentAlpha = 0.4f;

    /// <summary>最大の明るさ（15）で、面の色の何割を足すか。</summary>
    private const float GlowStrength = 0.6f;

    /// <summary>固体の材質を複製して、後ろが透けるアルファ合成にする（深度は書かない）（#158）。</summary>
    public static StandardMaterial3D CreateTranslucent(StandardMaterial3D solid)
    {
        var material = (StandardMaterial3D)solid.Duplicate();
        material.Transparency = BaseMaterial3D.TransparencyEnum.Alpha;
        material.DepthDrawMode = BaseMaterial3D.DepthDrawModeEnum.Disabled;
        material.AlbedoColor = new Color(solid.AlbedoColor, TranslucentAlpha);
        return material;
    }

    /// <summary>光る面に重ねる材質。絵 × 頂点色を、光の当たり方に関係なく加算する（#70）。</summary>
    public static StandardMaterial3D CreateGlow(StandardMaterial3D solid)
    {
        var material = (StandardMaterial3D)solid.Duplicate();
        material.ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded;
        material.BlendMode = BaseMaterial3D.BlendModeEnum.Add;
        // 霧を掛けると、霧の色まで加算されて面全体が白っぽくなる
        material.DisableFog = true;
        material.DepthDrawMode = BaseMaterial3D.DepthDrawModeEnum.Disabled;
        var c = solid.AlbedoColor;
        material.AlbedoColor = new Color(c.R * GlowStrength, c.G * GlowStrength, c.B * GlowStrength);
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
