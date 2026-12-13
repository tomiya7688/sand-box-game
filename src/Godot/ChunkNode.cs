using System.Collections.Generic;
using Godot;
using SandBox.Core;

namespace SandBox.GodotLayer;

/// <summary>1チャンク分のメッシュを表示するノード。固体と水はサーフェスごとに材質を割り当てる。</summary>
public partial class ChunkNode : MeshInstance3D
{
    private static StandardMaterial3D? _material;
    private static ShaderMaterial? _waterMaterial;

    public ChunkPos Pos { get; private set; }

    /// <summary>全チャンクで共有する材質をセットする（mod の絵を載せた atlas を使うため、起動時に 1 回呼ぶ）。</summary>
    public static void Configure(StandardMaterial3D material) => _material = material;

    /// <summary>水の材質をセットする（水のサーフェスに割り当てる。起動時に 1 回呼ぶ）。</summary>
    public static void ConfigureWater(ShaderMaterial material) => _waterMaterial = material;

    public void Rebuild(World world, ChunkPos pos, BlockRegistry registry, IReadOnlySet<ushort> animatedBlockIds, IReadOnlySet<WorldPos> hiddenCells)
    {
        Pos = pos;
        // 頂点はワールド座標で出力されるため、このノードは原点に置いたままにする（オフセットしない）
        var data = new ChunkMesher().Build(world, pos, registry, animatedBlockIds, hiddenCells);
        var surfaces = MeshConverter.ToChunkMesh(data);
        Mesh = surfaces.Mesh;
        _material ??= BlockMaterialFactory.Create(AtlasTextureBuilder.Build());
        if (surfaces.SolidSurface >= 0) SetSurfaceOverrideMaterial(surfaces.SolidSurface, _material);
        if (surfaces.WaterSurface >= 0 && _waterMaterial is not null) SetSurfaceOverrideMaterial(surfaces.WaterSurface, _waterMaterial);
    }
}
