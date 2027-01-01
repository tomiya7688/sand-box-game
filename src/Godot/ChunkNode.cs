using System.Collections.Generic;
using Godot;
using SandBox.Core;

namespace SandBox.GodotLayer;

/// <summary>1チャンク分のメッシュを表示するノード。固体・水・半透明はサーフェスごとに材質を割り当てる。</summary>
public partial class ChunkNode : MeshInstance3D
{
    private static StandardMaterial3D? _material;
    private static StandardMaterial3D? _translucentMaterial;
    private static StandardMaterial3D? _glowMaterial;
    private static ShaderMaterial? _waterMaterial;

    /// <summary>固体の共有材質（atlas の絵）。構造物のゴーストは、これを複製して半透明にする。</summary>
    public static StandardMaterial3D SharedMaterial => _material ??= BlockMaterialFactory.Create(AtlasTextureBuilder.Build());

    /// <summary>半透明ブロック（ガラスなど）の共有材質。</summary>
    public static StandardMaterial3D TranslucentMaterial =>
        _translucentMaterial ??= BlockMaterialFactory.CreateTranslucent(SharedMaterial);

    /// <summary>光る面（加算）の共有材質。</summary>
    public static StandardMaterial3D GlowMaterial => _glowMaterial ??= BlockMaterialFactory.CreateGlow(SharedMaterial);

    /// <summary>全チャンクで共有する材質をセットする（mod の絵を載せた atlas を使うため、起動時に 1 回呼ぶ）。</summary>
    public static void Configure(StandardMaterial3D material)
    {
        _material = material;
        _translucentMaterial = null;
        _glowMaterial = null;
    }

    /// <summary>水の材質をセットする（水のサーフェスに割り当てる。起動時に 1 回呼ぶ）。</summary>
    public static void ConfigureWater(ShaderMaterial material) => _waterMaterial = material;

    /// <returns>メッシュ化で出た警告。呼び出し側がログへ出す。</returns>
    public IReadOnlyList<string> Rebuild(World world, ChunkPos pos, BlockRegistry registry, IReadOnlySet<ushort> animatedBlockIds, IReadOnlySet<WorldPos> hiddenCells)
    {
        // 頂点はワールド座標で出力されるため、このノードは原点に置いたままにする（オフセットしない）
        var data = new ChunkMesher().Build(world, pos, registry, animatedBlockIds, hiddenCells);
        var surfaces = MeshConverter.ToChunkMesh(data);
        Mesh = surfaces.Mesh;
        if (surfaces.SolidSurface >= 0) SetSurfaceOverrideMaterial(surfaces.SolidSurface, SharedMaterial);
        if (surfaces.WaterSurface >= 0) SetSurfaceOverrideMaterial(surfaces.WaterSurface, _waterMaterial);
        if (surfaces.TranslucentSurface >= 0) SetSurfaceOverrideMaterial(surfaces.TranslucentSurface, TranslucentMaterial);
        if (surfaces.GlowSurface >= 0) SetSurfaceOverrideMaterial(surfaces.GlowSurface, GlowMaterial);
        return data.Warnings;
    }
}
