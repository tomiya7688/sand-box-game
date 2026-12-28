namespace SandBox.Core;

/// <summary>復帰位置の解決（Issue #492）。復帰位置が固体の中などのとき、同じ列の上の立てる場所を選ぶ。
/// 立てる場所は、そのマスが空気（または液体）で、その下が固体。読み込まれていないチャンクは立てる場所にしない（SpawnFinder と同じ考え）。</summary>
public static class RespawnSpot
{
    /// <summary>p が立てる場所なら p。固体の中などなら、同じ列の上へ最初の立てる場所を返す。上端まで無ければ null。</summary>
    public static WorldPos? Resolve(World world, WorldPos p)
    {
        for (int y = p.Y; y < Chunk.Height; y++)
        {
            var q = new WorldPos(p.X, y, p.Z);
            if (IsStandable(world, q)) return q;
        }
        return null;
    }

    private static bool IsStandable(World world, WorldPos p)
    {
        // 下のマスも同じ列（同じチャンク）なので、読み込みはこの 1 回だけ確かめればよい
        if (world.GetChunk(p.Chunk) is null || p.Y < 1) return false;
        return !IsSolid(world, world.GetBlock(p)) && IsSolid(world, world.GetBlock(new WorldPos(p.X, p.Y - 1, p.Z)));
    }

    private static bool IsSolid(World world, ushort id) => id != 0 && !world.Registry.Get(id).Liquid;
}
