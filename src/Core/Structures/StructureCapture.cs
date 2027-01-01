namespace SandBox.Core;

public enum CaptureReason { Ok, Empty, TooLarge, OutOfHeight, ChunkNotLoaded, FacingMissing }

public sealed record CaptureResult(CaptureReason Reason, StructureTemplate? Template, string Message);

/// <summary>ワールドの範囲から構造物テンプレートを作る。</summary>
public static class StructureCapture
{
    /// <summary>2 つの角（順不同）を含む箱を取り込む。原点は箱の最小の角。空気は含めない。Facing は HasFacing の形だけ。</summary>
    public static CaptureResult Capture(World world, WorldPos cornerA, WorldPos cornerB, string? name)
    {
        ArgumentNullException.ThrowIfNull(world);

        int minX = Math.Min(cornerA.X, cornerB.X), maxX = Math.Max(cornerA.X, cornerB.X);
        int minY = Math.Min(cornerA.Y, cornerB.Y), maxY = Math.Max(cornerA.Y, cornerB.Y);
        int minZ = Math.Min(cornerA.Z, cornerB.Z), maxZ = Math.Max(cornerA.Z, cornerB.Z);
        long sx = (long)maxX - minX + 1, sy = (long)maxY - minY + 1, sz = (long)maxZ - minZ + 1;

        if (sx > StructureLimits.MaxX || sy > StructureLimits.MaxY || sz > StructureLimits.MaxZ)
            return Fail(CaptureReason.TooLarge,
                $"範囲が大きすぎます（{sx}×{sy}×{sz}。上限は {StructureLimits.MaxX}×{StructureLimits.MaxY}×{StructureLimits.MaxZ}）");
        // 終端の次の値が int を超える範囲は、FillOperation と同じく TooLarge で拒否する。
        if ((long)maxX + 1 > int.MaxValue || (long)maxZ + 1 > int.MaxValue)
            return Fail(CaptureReason.TooLarge, "範囲が座標の上限を超えます");
        if (minY < 0 || maxY >= Chunk.Height)
            return Fail(CaptureReason.OutOfHeight, "範囲が高さの外にあります");

        var minChunk = new WorldPos(minX, 0, minZ).Chunk;
        var maxChunk = new WorldPos(maxX, 0, maxZ).Chunk;
        for (var cx = minChunk.CX; cx <= maxChunk.CX; cx++)
        for (var cz = minChunk.CZ; cz <= maxChunk.CZ; cz++)
            if (world.GetChunk(new ChunkPos(cx, cz)) is null)
                return Fail(CaptureReason.ChunkNotLoaded, $"範囲内のチャンク ({cx}, {cz}) が読み込まれていません");

        var cells = new List<StructureCell>();
        for (var y = minY; y <= maxY; y++)
        for (long z = minZ; z <= maxZ; z++)
        for (long x = minX; x <= maxX; x++)
        {
            var p = new WorldPos((int)x, y, (int)z);
            var id = world.GetBlock(p);
            if (id == 0) continue;
            var def = world.Registry.Get(id);
            // 向きを持つ形で向きが取れないときは取り込みを止める。北向きに黙って置き換えると、設置の向きが変わってしまう（#111）。
            Facing? facing = null;
            if (def.Shape?.HasFacing == true)
            {
                if (world.GetFacing(p) is not { } stored)
                    return Fail(CaptureReason.FacingMissing,
                        $"向きの無いブロックがあります（{p.X}, {p.Y}, {p.Z}）。置き直してから取り込んでください");
                facing = stored;
            }
            cells.Add(new StructureCell((int)(x - minX), y - minY, (int)(z - minZ), def.Name, facing));
        }

        if (cells.Count == 0) return Fail(CaptureReason.Empty, "範囲に置かれたブロックがありません");
        if (cells.Count > StructureLimits.MaxCells)
            return Fail(CaptureReason.TooLarge, $"ブロックが多すぎます（{cells.Count} 個。上限は {StructureLimits.MaxCells} 個）");

        if (!StructureTemplate.TryCreate(name, new StructureSize((int)sx, (int)sy, (int)sz), cells, null, out var template, out var error))
            return Fail(CaptureReason.TooLarge, error);
        return new CaptureResult(CaptureReason.Ok, template, $"{cells.Count} 個のブロックを取り込みました");
    }

    private static CaptureResult Fail(CaptureReason reason, string message) => new(reason, null, message);
}
