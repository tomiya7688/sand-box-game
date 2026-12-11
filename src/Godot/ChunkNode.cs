using System.Collections.Generic;
using Godot;
using SandBox.Core;

namespace SandBox.GodotLayer;

/// <summary>1チャンク分のメッシュを表示するノード。</summary>
public partial class ChunkNode : MeshInstance3D
{
    private static StandardMaterial3D? _material;

    public ChunkPos Pos { get; private set; }

    public void Rebuild(World world, ChunkPos pos, BlockRegistry registry, IReadOnlySet<ushort> animatedBlockIds, IReadOnlySet<WorldPos> hiddenCells)
    {
        Pos = pos;
        // 頂点はワールド座標で出力されるため、このノードは原点に置いたままにする（オフセットしない）
        var data = new ChunkMesher().Build(world, pos, registry, animatedBlockIds, hiddenCells);
        Mesh = MeshConverter.ToArrayMesh(data);
        _material ??= BlockMaterialFactory.Create(AtlasTextureBuilder.Build());
        MaterialOverride = _material;
    }
}
