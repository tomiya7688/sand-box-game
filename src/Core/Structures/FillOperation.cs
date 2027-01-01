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

        var box = Box.From(cornerA, cornerB);
        var failure = Validate(world, box, blockId);
        if (failure is not null) return failure;

        // 先に変えるセルを全部集めてから書く。範囲の検証はここまでで済んでいるので、書き込みの途中で拒否されることはない。
        // 向きは置き換えられるセルから読み、置換先へ引き継ぐ（向きを持たないセルは North、単独の設置と同じ既定値）。
        var changes = new List<(WorldPos Pos, Facing Facing)>();
        for (var y = box.MinY; y <= box.MaxY; y++)
        for (long z = box.MinZ; z <= box.MaxZ; z++)
        for (long x = box.MinX; x <= box.MaxX; x++)
        {
            if (!InShape(mode, (int)x, y, (int)z, box)) continue;
            var p = new WorldPos((int)x, y, (int)z);
            if (world.GetBlock(p) != blockId && !world.IsFloorLocked(p)) changes.Add((p, world.GetFacing(p) ?? Facing.North));
        }

        foreach (var (p, facing) in changes) world.SetBlock(p, blockId, facing);
        return new FillResult(FillReason.Ok, changes.Count, $"{changes.Count} セルを埋めました");
    }

    /// <summary>
    /// 箱の中で、ブロック ID が fromBlockId のセルだけを toBlockId に変える。他の種類と空気は変えない。
    /// 検証（体積・高さ・未登録 ID・チャンク読み込み）は Fill と同じで、通らなければ 1 つも変えない。
    /// </summary>
    public static FillResult ReplaceBlocks(World world, WorldPos cornerA, WorldPos cornerB, ushort fromBlockId, ushort toBlockId)
    {
        ArgumentNullException.ThrowIfNull(world);

        var box = Box.From(cornerA, cornerB);
        var failure = Validate(world, box, toBlockId);
        if (failure is not null) return failure;

        // 向きは置換元のセルから読み、置換先へ引き継ぐ（向きを持たない置換元は North、単独の設置と同じ既定値）。
        var changes = new List<(WorldPos Pos, Facing Facing)>();
        if (fromBlockId != toBlockId)
        {
            for (var y = box.MinY; y <= box.MaxY; y++)
            for (long z = box.MinZ; z <= box.MaxZ; z++)
            for (long x = box.MinX; x <= box.MaxX; x++)
            {
                var p = new WorldPos((int)x, y, (int)z);
                if (world.GetBlock(p) == fromBlockId && !world.IsFloorLocked(p))
                    changes.Add((p, world.GetFacing(p) ?? Facing.North));
            }
        }

        foreach (var (p, facing) in changes) world.SetBlock(p, toBlockId, facing);
        return new FillResult(FillReason.Ok, changes.Count, $"{changes.Count} セルを置き換えました");
    }

    /// <summary>範囲の検証。通れば null、拒否なら理由を返す。Fill と ReplaceBlocks で共通。</summary>
    private static FillResult? Validate(World world, Box box, ushort blockId)
    {
        // 寸法（座標の範囲・高さ）を体積より先に判定する（#74）。
        // 終端の次の値（MaxX + 1、MaxZ + 1）が int.MaxValue を超える範囲は TooLarge で拒否する。int.MaxValue ちょうどは通す。
        if ((long)box.MaxX + 1 > int.MaxValue || (long)box.MaxZ + 1 > int.MaxValue)
            return Fail(FillReason.TooLarge, "範囲が座標の上限を超えます");
        if (blockId >= world.Registry.Count)
            return Fail(FillReason.UnknownBlock, $"未登録のブロック ID です（{blockId}）");
        if (box.MinY < 0 || box.MaxY >= Chunk.Height)
            return Fail(FillReason.OutOfHeight, "範囲が高さの外にあります");
        if (box.Volume > FillLimits.MaxVolume)
            return Fail(FillReason.TooLarge,
                $"範囲が大きすぎます（{box.Volume} セル。上限は {FillLimits.MaxVolume} セル）");

        var minChunk = new WorldPos(box.MinX, 0, box.MinZ).Chunk;
        var maxChunk = new WorldPos(box.MaxX, 0, box.MaxZ).Chunk;
        for (var cx = minChunk.CX; cx <= maxChunk.CX; cx++)
        for (var cz = minChunk.CZ; cz <= maxChunk.CZ; cz++)
            if (world.GetChunk(new ChunkPos(cx, cz)) is null)
                return Fail(FillReason.ChunkNotLoaded, $"範囲内のチャンク ({cx}, {cz}) が読み込まれていません");
            else if (world.IsReadOnly(new ChunkPos(cx, cz)))
                return Fail(FillReason.ChunkNotLoaded, $"範囲内のチャンク ({cx}, {cz}) はファイルを読めなかったため読み取り専用です");

        return null;
    }

    /// <summary>2 つの角から作る、軸に沿った箱（両端を含む）。</summary>
    private readonly record struct Box(int MinX, int MaxX, int MinY, int MaxY, int MinZ, int MaxZ)
    {
        public static Box From(WorldPos a, WorldPos b) => new(
            Math.Min(a.X, b.X), Math.Max(a.X, b.X),
            Math.Min(a.Y, b.Y), Math.Max(a.Y, b.Y),
            Math.Min(a.Z, b.Z), Math.Max(a.Z, b.Z));

        // 各辺は最大 2^32 セルなので、3 辺の積は最大 2^96 になり long では溢れる。Int128 なら真の体積をそのまま比べられる。
        public Int128 Volume => (Int128)((long)MaxX - MinX + 1) * ((long)MaxY - MinY + 1) * ((long)MaxZ - MinZ + 1);
    }

    /// <summary>セルが形の中に入るか。hollow は箱の面に触れるセル、outline は 2 軸以上で箱の端に触れるセル（辺）。</summary>
    private static bool InShape(FillMode mode, int x, int y, int z, Box box)
    {
        switch (mode)
        {
            case FillMode.Replace:
                return true;
            case FillMode.Hollow:
                return x == box.MinX || x == box.MaxX || y == box.MinY || y == box.MaxY || z == box.MinZ || z == box.MaxZ;
            case FillMode.Outline:
                int edge = (x == box.MinX || x == box.MaxX ? 1 : 0)
                         + (y == box.MinY || y == box.MaxY ? 1 : 0)
                         + (z == box.MinZ || z == box.MaxZ ? 1 : 0);
                return edge >= 2;
            default:
                return false;
        }
    }

    private static FillResult Fail(FillReason reason, string message) => new(reason, 0, message);
}
