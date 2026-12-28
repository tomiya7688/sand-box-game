namespace SandBox.Core;

/// <summary>開始位置（x, y, z）。y は立つ位置（地表の上の空気）。</summary>
public readonly record struct SpawnPoint(int X, int Y, int Z);

/// <summary>terrain-1 の開始位置（設計 §5.3）。原点から近い順（正方形の同じ距離は z、x の順）に、水面より高い列を探す。
/// 見つからなければ原点の列の地表の上（地表が水面より低いときは水面の上）。乱数を使わず、同じ生成器と seed なら同じ結果。</summary>
public static class SpawnFinder
{
    /// <summary>探索の半径（ブロック数、原点からの最大の水平距離）。</summary>
    public const int SearchRadius = 64;

    public static SpawnPoint Find(TerrainOneGenerator gen, long seed)
    {
        for (int d = 0; d <= SearchRadius; d++)
        for (int z = -d; z <= d; z++)
        for (int x = -d; x <= d; x++)
        {
            // 同じ距離の外周だけを見る（内側は前の距離で見済み）
            if (Math.Max(Math.Abs(x), Math.Abs(z)) != d) continue;
            int h = gen.SurfaceHeightAt(seed, x, z);
            // 周囲 3×3 の地表が掘られた列（洞窟の入口）は避ける（spec 2026-12-28 §8）
            if (h > gen.SeaLevel && !gen.IsSurfaceDugAround(seed, x, z)) return new SpawnPoint(x, ClampToWorld(h + 1), z);
        }
        // 陸が無いときは原点の列の地表の上
        return Surface(gen, seed);
    }

    /// <summary>原点（x=0、z=0）の列の一番上の空気でないブロックの 1 マス上（設計 2026-12-28 §5）。
    /// 地表が水面より低いと水の中に出るので、水面の上から始める。新しいワールドの初期地点を world.json に保存するときに使う。</summary>
    public static SpawnPoint Surface(TerrainOneGenerator gen, long seed)
        => new(0, ClampToWorld(Math.Max(gen.SurfaceHeightAt(seed, 0, 0), gen.SeaLevel) + 1), 0);

    /// <summary>出現の Y を世界の範囲（0 〜 Chunk.Height - 1）に収める。水面が最上段にあると 1 マス上が範囲外になるため（#515）。</summary>
    private static int ClampToWorld(int y) => Math.Min(y, Chunk.Height - 1);
}
