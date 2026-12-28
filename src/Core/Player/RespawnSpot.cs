namespace SandBox.Core;

/// <summary>復帰位置の解決（Issue #492）。復帰位置が固体の中などのとき、同じ列の上の立てる場所を選ぶ。
/// 立てる場所は、そのマスが空気（または液体）で、その下が固体。読み込まれていないチャンクは立てる場所にしない（SpawnFinder と同じ考え）。</summary>
public static class RespawnSpot
{
    /// <summary>立てる場所が無い列で、出発地点（firstSpawn）へ復帰位置を置くときの警告。EffectPlanner の警告と同じ経路（List&lt;string&gt;）へ足す。</summary>
    public const string NoStandableSpotWarningWithSpawn =
        "この柱に立てる場所がないため、世界の出発地点へ戻します";

    /// <summary>立てる場所が無い列で、出発地点が無いため同じ列の空いている場所へ復帰位置を置くときの警告。EffectPlanner の警告と同じ経路（List&lt;string&gt;）へ足す。</summary>
    public const string NoStandableSpotWarningInColumn =
        "この柱に立てる場所がないため、同じ柱の空いている場所へ戻します";

    /// <summary>復帰位置を世界の中の安全な場所に解決する。立てる場所があればそれ（<see cref="FindStandable"/>）。
    /// 無ければ、同じ列の下へ向かって最初の立てる場所（空気が Y と Y+1、下が固体）を返す。それも無ければ、<paramref name="firstSpawn"/>（世界の出発地点）に置く。
    /// 出発地点も無いとき（呼び出し側が渡さなかったとき）は、同じ列の空気の場所（固体でない最初のマス）を返し、列が全部固体なら世界の上端（Y=255）に置く。
    /// どの場合も立てる場所が無かったときは <paramref name="warnings"/> に警告を足す。
    /// 復帰位置の Y が世界の外（256 など）でも、0 〜 Chunk.Height - 1 に丸めてから探す。</summary>
    public static WorldPos Resolve(World world, WorldPos p, List<string>? warnings = null, WorldPos? firstSpawn = null)
        => FindStandable(world, p) ?? FallbackStandable(world, p, warnings, firstSpawn);

    /// <summary>p が立てる場所なら p。固体の中などなら、同じ列の上へ最初の立てる場所を返す。上端まで無ければ null。</summary>
    public static WorldPos? FindStandable(World world, WorldPos p)
    {
        for (int y = p.Y; y < Chunk.Height; y++)
        {
            var q = new WorldPos(p.X, y, p.Z);
            if (IsStandable(world, q)) return q;
        }
        return null;
    }

    /// <summary>立てる場所が上に無いとき。丸めた Y から下へ、空気が 2 マス続き下が固体の最初の場所を返す。無ければ警告を足し、
    /// <paramref name="firstSpawn"/> があればそこへ、無ければ同じ列の空気の場所（上端は世界の上端）へ置く。</summary>
    private static WorldPos FallbackStandable(World world, WorldPos p, List<string>? warnings, WorldPos? firstSpawn)
    {
        int top = Math.Clamp(p.Y, 0, Chunk.Height - 1);
        for (int y = top; y >= 1; y--)
        {
            var q = new WorldPos(p.X, y, p.Z);
            if (IsStandableWithHeadroom(world, q)) return q;
        }
        if (firstSpawn is { } spawn)
        {
            warnings?.Add(NoStandableSpotWarningWithSpawn);
            return spawn;
        }
        // 出発地点が渡されていないとき: 同じ列で固体でない最初のマス（読み込まれていなければ上端）
        warnings?.Add(NoStandableSpotWarningInColumn);
        if (world.GetChunk(new WorldPos(p.X, top, p.Z).Chunk) is null) return new WorldPos(p.X, Chunk.Height - 1, p.Z);
        for (int y = top; y >= 0; y--)
        {
            var q = new WorldPos(p.X, y, p.Z);
            if (!IsSolid(world, world.GetBlock(q))) return q;
        }
        return new WorldPos(p.X, Chunk.Height - 1, p.Z);
    }

    private static bool IsStandable(World world, WorldPos p)
    {
        // 下のマスも同じ列（同じチャンク）なので、読み込みはこの 1 回だけ確かめればよい
        if (world.GetChunk(p.Chunk) is null || p.Y < 1) return false;
        return !IsSolid(world, world.GetBlock(p)) && IsSolid(world, world.GetBlock(new WorldPos(p.X, p.Y - 1, p.Z)));
    }

    // 立てる場所に加えて、頭の上（Y+1）も空いていること。上端（Y+1 が世界の外）は空いていないとみなす。読み込まれていない列は確かめられないので立てる場所にしない
    private static bool IsStandableWithHeadroom(World world, WorldPos p)
    {
        if (!IsStandable(world, p) || p.Y + 1 >= Chunk.Height) return false;
        return !IsSolid(world, world.GetBlock(new WorldPos(p.X, p.Y + 1, p.Z)));
    }

    private static bool IsSolid(World world, ushort id) => id != 0 && !world.Registry.Get(id).Liquid;
}
