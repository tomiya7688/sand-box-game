namespace SandBox.Core;

/// <summary>
/// 構造物を置く前の半透明の表示（ゴースト）に使うメッシュを作る。
/// 回転後のテンプレートを一時 World（原点 y=0、x/z は 0 始まり）に書き、チャンクごとに ChunkMesher で作る。
/// 頂点は原点基準なので、表示は位置の移動だけで置ける。周りの既存ブロックとの接続は反映しない。
/// 未登録のブロックは飛ばす（Check が UnknownBlock で赤にする）。
/// </summary>
public static class StructureGhost
{
    /// <summary>template を quarterTurns 回してから、チャンクごとのメッシュを返す。描くものが無ければ空。</summary>
    public static IReadOnlyList<MeshData> Build(StructureTemplate template, int quarterTurns, BlockRegistry registry)
    {
        ArgumentNullException.ThrowIfNull(template);
        ArgumentNullException.ThrowIfNull(registry);

        var rotated = StructureRotator.Rotate(template, quarterTurns);
        var world = new World(registry);
        var chunks = new HashSet<ChunkPos>();
        foreach (var cell in rotated.Cells)
        {
            if (!registry.TryIdOf(cell.Block, out var id)) continue;
            var p = new WorldPos(cell.X, cell.Y, cell.Z);
            if (chunks.Add(p.Chunk)) world.AddChunk(new Chunk(p.Chunk));
            world.SetBlock(p, id, cell.Facing ?? Facing.North);
        }

        var mesher = new ChunkMesher();
        return chunks.Select(pos => mesher.Build(world, pos, registry)).ToList();
    }
}
