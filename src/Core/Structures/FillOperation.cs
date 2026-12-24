namespace SandBox.Core;

/// <summary>fill（範囲を一括で埋める）の形。replace は全部、hollow は外周の面だけ、outline は辺だけ。</summary>
public enum FillMode { Replace, Hollow, Outline }

public enum FillReason { Ok, TooLarge, OutOfHeight, ChunkNotLoaded, UnknownBlock }

/// <summary>ChangedCount は、ブロック ID が実際に変わったセルの数。拒否したときは 0 で、セルは 1 つも変えない。</summary>
public sealed record FillResult(FillReason Reason, int ChangedCount, string Message);

/// <summary>fill 専用の体積の上限。構造テンプレートの上限（StructureLimits）とは別。</summary>
public static class FillLimits
{
    public const int MaxVolume = 32768;
}

/// <summary>2 つの角（順不同）で決まる箱を、指定の形で 1 種類のブロックに置き換える。</summary>
public static class FillOperation
{
    public static FillResult Fill(World world, WorldPos cornerA, WorldPos cornerB, FillMode mode, ushort blockId)
    {
        ArgumentNullException.ThrowIfNull(world);
        if (!Enum.IsDefined(mode)) throw new ArgumentOutOfRangeException(nameof(mode), mode, "未知の fill モードです。");

        int minX = Math.Min(cornerA.X, cornerB.X), maxX = Math.Max(cornerA.X, cornerB.X);
        int minY = Math.Min(cornerA.Y, cornerB.Y), maxY = Math.Max(cornerA.Y, cornerB.Y);
        int minZ = Math.Min(cornerA.Z, cornerB.Z), maxZ = Math.Max(cornerA.Z, cornerB.Z);
        long sx = (long)maxX - minX + 1, sy = (long)maxY - minY + 1, sz = (long)maxZ - minZ + 1;
        long volume = sx * sy * sz;

        if (volume > FillLimits.MaxVolume)
            return Fail(FillReason.TooLarge,
                $"範囲が大きすぎます（{volume} セル。上限は {FillLimits.MaxVolume} セル）");
        if (blockId >= world.Registry.Count)
            return Fail(FillReason.UnknownBlock, $"未登録のブロック ID です（{blockId}）");
        if (minY < 0 || maxY >= Chunk.Height)
            return Fail(FillReason.OutOfHeight, "範囲が高さの外にあります");

        var minChunk = new WorldPos(minX, 0, minZ).Chunk;
        var maxChunk = new WorldPos(maxX, 0, maxZ).Chunk;
        for (var cx = minChunk.CX; cx <= maxChunk.CX; cx++)
        for (var cz = minChunk.CZ; cz <= maxChunk.CZ; cz++)
            if (world.GetChunk(new ChunkPos(cx, cz)) is null)
                return Fail(FillReason.ChunkNotLoaded, $"範囲内のチャンク ({cx}, {cz}) が読み込まれていません");

        // 先に変えるセルを全部集めてから書く。範囲の検証はここまでで済んでいるので、書き込みの途中で拒否されることはない。
        var changes = new List<WorldPos>();
        for (var y = minY; y <= maxY; y++)
        for (var z = minZ; z <= maxZ; z++)
        for (var x = minX; x <= maxX; x++)
        {
            if (!InShape(mode, x, y, z, minX, maxX, minY, maxY, minZ, maxZ)) continue;
            var p = new WorldPos(x, y, z);
            if (world.GetBlock(p) != blockId) changes.Add(p);
        }

        foreach (var p in changes) world.SetBlock(p, blockId);
        return new FillResult(FillReason.Ok, changes.Count, $"{changes.Count} セルを埋めました");
    }

    /// <summary>セルが形の中に入るか。hollow は箱の面に触れるセル、outline は 2 軸以上で箱の端に触れるセル（辺）。</summary>
    private static bool InShape(FillMode mode, int x, int y, int z,
        int minX, int maxX, int minY, int maxY, int minZ, int maxZ)
    {
        switch (mode)
        {
            case FillMode.Replace:
                return true;
            case FillMode.Hollow:
                return x == minX || x == maxX || y == minY || y == maxY || z == minZ || z == maxZ;
            case FillMode.Outline:
                int edge = (x == minX || x == maxX ? 1 : 0)
                         + (y == minY || y == maxY ? 1 : 0)
                         + (z == minZ || z == maxZ ? 1 : 0);
                return edge >= 2;
            default:
                return false;
        }
    }

    private static FillResult Fail(FillReason reason, string message) => new(reason, 0, message);
}
