namespace SandBox.Core;

/// <summary>新しいワールドの開始位置を探す（docs/superpowers/specs/2026-12-26-world-generation-design.md §5.3）。
/// 原点付近の水に沈んでいない列を、原点から外側へ決まった順で探し、その地表の上にする。</summary>
public static class SpawnFinder
{
    /// <summary>探索の中心の列（従来の開始位置と同じ x = z = 8）。</summary>
    public const int OriginColumn = 8;

    /// <summary>中心から調べる距離の上限（ブロック）。</summary>
    public const int DefaultRadius = 64;

    /// <summary>地表の y からプレイヤーを置く高さまでの差（平らな地面の従来値と同じ）。</summary>
    public const int HeightAboveSurface = 4;

    /// <summary>開始位置を返す。地表が水でなく seaLevel 以上の列が半径内に無ければ、中心の列の水面より上にする。</summary>
    public static (double X, double Y, double Z) Find(
        IWorldGenerator generator, long seed, ushort water, int seaLevel, int radius = DefaultRadius)
    {
        var chunks = new Dictionary<ChunkPos, Chunk>();
        for (int r = 0; r <= radius; r++)
        for (int dz = -r; dz <= r; dz++)
        for (int dx = -r; dx <= r; dx++)
        {
            // 半径 r の正方形の外周だけを調べる
            if (Math.Max(Math.Abs(dx), Math.Abs(dz)) != r) continue;
            int x = OriginColumn + dx, z = OriginColumn + dz;
            var (y, block) = Surface(x, z);
            if (y >= seaLevel && block != water) return At(x, y, z);
        }
        return At(OriginColumn, Math.Max(Surface(OriginColumn, OriginColumn).Y, seaLevel), OriginColumn);

        // 列の中で一番高い空気でないブロック。無ければ y = -1
        (int Y, ushort Block) Surface(int x, int z)
        {
            var pos = ChunkPos.FromWorld(new WorldPos(x, 0, z));
            if (!chunks.TryGetValue(pos, out var chunk)) chunks[pos] = chunk = generator.Generate(pos, seed);
            int lx = x - pos.CX * Chunk.SizeXZ, lz = z - pos.CZ * Chunk.SizeXZ;
            for (int y = Chunk.Height - 1; y >= 0; y--)
            {
                ushort b = chunk.Get(lx, y, lz);
                if (b != 0) return (y, b);
            }
            return (-1, 0);
        }

        static (double, double, double) At(int x, int y, int z) => (x + 0.5, y + HeightAboveSurface, z + 0.5);
    }
}
