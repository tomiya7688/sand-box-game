namespace SandBox.Core;

public enum MaterialReason { Ok, TooLarge, OutOfHeight, ChunkNotLoaded }

/// <summary>ブロック ID（名前空間つき）ごとの個数。</summary>
public readonly record struct MaterialEntry(string Block, int Count);

/// <summary>
/// 材料リストの結果。Ok のときだけ Size、Total、Entries が意味を持つ。
/// Entries は個数の多い順、同数は ID の文字列順。空気は含まない。
/// </summary>
public sealed record MaterialCountResult(MaterialReason Reason, string Message, StructureSize Size, int Total, IReadOnlyList<MaterialEntry> Entries);

/// <summary>2 つの角（順不同）で決まる箱の中のブロックを、ID ごとに数える。テンプレートは作らない。</summary>
public static class MaterialCount
{
    /// <summary>体積の上限は fill と同じ（FillLimits.MaxVolume）。構造テンプレートの上限（StructureLimits）は使わない。</summary>
    public static MaterialCountResult Count(World world, WorldPos cornerA, WorldPos cornerB)
    {
        ArgumentNullException.ThrowIfNull(world);

        int minX = Math.Min(cornerA.X, cornerB.X), maxX = Math.Max(cornerA.X, cornerB.X);
        int minY = Math.Min(cornerA.Y, cornerB.Y), maxY = Math.Max(cornerA.Y, cornerB.Y);
        int minZ = Math.Min(cornerA.Z, cornerB.Z), maxZ = Math.Max(cornerA.Z, cornerB.Z);
        long sx = (long)maxX - minX + 1, sy = (long)maxY - minY + 1, sz = (long)maxZ - minZ + 1;
        // 各辺は最大 2^32 なので、3 辺の積は long では溢れる（#255）。Int128 なら真の体積をそのまま比べられる。
        Int128 volume = (Int128)sx * sy * sz;

        // 寸法（座標の範囲・高さ）を体積より先に判定する（#74）。
        // 終端の次の値が int を超える範囲は、FillOperation と同じく TooLarge で拒否する。
        if ((long)maxX + 1 > int.MaxValue || (long)maxZ + 1 > int.MaxValue)
            return Fail(MaterialReason.TooLarge, "範囲が座標の上限を超えます");
        if (minY < 0 || maxY >= Chunk.Height)
            return Fail(MaterialReason.OutOfHeight, "範囲が高さの外にあります");
        if (volume > FillLimits.MaxVolume)
            return Fail(MaterialReason.TooLarge,
                $"範囲が大きすぎます（{volume} セル。上限は {FillLimits.MaxVolume} セル）");

        var minChunk = new WorldPos(minX, 0, minZ).Chunk;
        var maxChunk = new WorldPos(maxX, 0, maxZ).Chunk;
        for (var cx = minChunk.CX; cx <= maxChunk.CX; cx++)
        for (var cz = minChunk.CZ; cz <= maxChunk.CZ; cz++)
            if (world.GetChunk(new ChunkPos(cx, cz)) is null)
                return Fail(MaterialReason.ChunkNotLoaded, $"範囲内のチャンク ({cx}, {cz}) が読み込まれていません");

        var counts = new Dictionary<ushort, int>();
        for (var y = minY; y <= maxY; y++)
        for (long z = minZ; z <= maxZ; z++)
        for (long x = minX; x <= maxX; x++)
        {
            var id = world.GetBlock(new WorldPos((int)x, y, (int)z));
            if (id == 0) continue;
            counts[id] = counts.TryGetValue(id, out var n) ? n + 1 : 1;
        }

        var entries = counts
            .Select(kv => new MaterialEntry(world.Registry.Get(kv.Key).Name, kv.Value))
            .OrderByDescending(e => e.Count)
            .ThenBy(e => e.Block, StringComparer.Ordinal)
            .ToList();
        int total = entries.Sum(e => e.Count);

        return new MaterialCountResult(MaterialReason.Ok, $"{sx}×{sy}×{sz} の範囲、合計 {total} 個",
            new StructureSize((int)sx, (int)sy, (int)sz), total, entries);
    }

    private static MaterialCountResult Fail(MaterialReason reason, string message) =>
        new(reason, message, default, 0, Array.Empty<MaterialEntry>());
}
