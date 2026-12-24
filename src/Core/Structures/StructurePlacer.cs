namespace SandBox.Core;

/// <summary>構造物を「全部置くか、何も置かないか」で World に置く。</summary>
public static class StructurePlacer
{
    /// <summary>template を quarterTurns 回して、回転後の最小の角を origin に合わせて置く。</summary>
    public static PlaceResult Place(World world, StructureTemplate template, int quarterTurns, WorldPos origin)
    {
        ArgumentNullException.ThrowIfNull(world);
        ArgumentNullException.ThrowIfNull(template);

        var rotated = StructureRotator.Rotate(template, quarterTurns);
        var size = rotated.Size;
        if (size.X > StructureLimits.MaxX || size.Y > StructureLimits.MaxY || size.Z > StructureLimits.MaxZ
            || rotated.Cells.Count > StructureLimits.MaxCells)
            return new PlaceResult(PlaceReason.TooLarge, 0, null, null, 1);

        var registry = world.Registry;
        var cells = rotated.Cells;
        // 座標の加算の前に溢れを検査する。溢れるセルがあれば、折り返して別の場所に書かないよう拒否する（何も書かない）。
        if (cells.Any(c => !FitsInInt(origin.X, c.X) || !FitsInInt(origin.Y, c.Y) || !FitsInInt(origin.Z, c.Z)))
            return new PlaceResult(PlaceReason.TooLarge, 0, null, null, 1);

        var positions = new WorldPos[cells.Count];
        for (var i = 0; i < cells.Count; i++)
            positions[i] = new WorldPos(origin.X + cells[i].X, origin.Y + cells[i].Y, origin.Z + cells[i].Z);

        // 検査は項目ごとに全セルを走査し、最初に失敗した項目の理由を返す（書き込みは一切しない）。
        // 順序: OutOfHeight -> ChunkNotLoaded -> Blocked -> UnknownBlock -> InvalidFacing。
        var rejection = Scan(cells, positions, p => p.Y < 0 || p.Y >= Chunk.Height, _ => null, PlaceReason.OutOfHeight)
            ?? Scan(cells, positions, p => world.GetChunk(p.Chunk) is null, _ => null, PlaceReason.ChunkNotLoaded)
            ?? Scan(cells, positions, p => IsBlocked(world, rotated, p, out _), p => BlockNameAt(world, p), PlaceReason.Blocked)
            ?? ScanUnknown(cells, positions, registry)
            ?? ScanFacing(cells, positions);
        if (rejection is not null) return rejection;

        for (var i = 0; i < cells.Count; i++)
        {
            registry.TryIdOf(cells[i].Block, out var id);
            world.SetBlock(positions[i], id, cells[i].Facing ?? Facing.North);
        }
        return new PlaceResult(PlaceReason.Ok, cells.Count, null, null, 0);
    }

    private static bool FitsInInt(int origin, int offset)
    {
        var sum = (long)origin + offset;
        return sum >= int.MinValue && sum <= int.MaxValue;
    }

    private static PlaceResult? Scan(IReadOnlyList<StructureCell> cells, WorldPos[] positions,
        Func<WorldPos, bool> fails, Func<WorldPos, string?> nameOf, PlaceReason reason)
    {
        WorldPos? first = null;
        string? name = null;
        var count = 0;
        for (var i = 0; i < cells.Count; i++)
        {
            if (!fails(positions[i])) continue;
            if (first is null) { first = positions[i]; name = nameOf(positions[i]); }
            count++;
        }
        return count == 0 ? null : new PlaceResult(reason, 0, first, name, count);
    }

    private static PlaceResult? ScanUnknown(IReadOnlyList<StructureCell> cells, WorldPos[] positions, BlockRegistry registry)
    {
        WorldPos? first = null;
        string? name = null;
        var count = 0;
        for (var i = 0; i < cells.Count; i++)
        {
            if (registry.TryIdOf(cells[i].Block, out _)) continue;
            if (first is null) { first = positions[i]; name = cells[i].Block; }
            count++;
        }
        return count == 0 ? null : new PlaceResult(PlaceReason.UnknownBlock, 0, first, name, count);
    }

    private static PlaceResult? ScanFacing(IReadOnlyList<StructureCell> cells, WorldPos[] positions)
    {
        WorldPos? first = null;
        var count = 0;
        for (var i = 0; i < cells.Count; i++)
        {
            if (cells[i].Facing is not { } f || (int)f is >= 0 and <= 3) continue;
            if (first is null) first = positions[i];
            count++;
        }
        return count == 0 ? null : new PlaceResult(PlaceReason.InvalidFacing, 0, first, null, count);
    }

    private static string? BlockNameAt(World world, WorldPos p) => world.Registry.Get(world.GetBlock(p)).Name;

    private static bool IsBlocked(World world, StructureTemplate template, WorldPos p, out string name)
    {
        var existing = world.GetBlock(p);
        name = "";
        if (existing == 0) return false;
        name = world.Registry.Get(existing).Name;
        return !template.Replaceable.Contains(name);
    }
}
