namespace SandBox.Core;

/// <summary>構造物を「全部置くか、何も置かないか」で World に置く。</summary>
public static class StructurePlacer
{
    /// <summary>
    /// template を quarterTurns 回して、回転後の最小の角を origin に合わせて置けるかを調べる。World は一切書き換えない。
    /// 置けるとき Ok（PlacedCount は 0。書いていないため）、置けないとき理由と最初の失敗セルを返す。
    /// Place と同じ判定を通るので、Check が Ok なら Place は書く。
    /// </summary>
    public static PlaceResult Check(World world, StructureTemplate template, int quarterTurns, WorldPos origin)
    {
        var (rejection, _) = Evaluate(world, template, quarterTurns, origin);
        return rejection ?? new PlaceResult(PlaceReason.Ok, 0, null, null, 0);
    }

    /// <summary>template を quarterTurns 回して、回転後の最小の角を origin に合わせて置く。</summary>
    public static PlaceResult Place(World world, StructureTemplate template, int quarterTurns, WorldPos origin)
    {
        var (rejection, plan) = Evaluate(world, template, quarterTurns, origin);
        if (rejection is not null) return rejection;

        var registry = world.Registry;
        var cells = plan!.Rotated.Cells;
        var positions = plan.Positions;
        for (var i = 0; i < cells.Count; i++)
        {
            registry.TryIdOf(cells[i].Block, out var id);
            world.SetBlock(positions[i], id, cells[i].Facing ?? Facing.North);
        }
        return new PlaceResult(PlaceReason.Ok, cells.Count, null, null, 0);
    }

    // 回転・範囲・検査までを行う。拒否なら理由を、通ったら書く内容（回転後のテンプレートと各セルの座標）を返す。書き込みはしない。
    private static (PlaceResult? Rejection, Plan? Plan) Evaluate(World world, StructureTemplate template, int quarterTurns, WorldPos origin)
    {
        ArgumentNullException.ThrowIfNull(world);
        ArgumentNullException.ThrowIfNull(template);

        // 向きの検査は回転の前の元テンプレートで行う。回転すると範囲外の向きが mod 4 で正規化され、通ってしまうため。
        var invalidFacing = template.Cells.Where(c => c.Facing is { } f && ((int)f < 0 || (int)f > 3)).ToList();

        // 寸法の超過は回転の前に判定する。StructureRotator.Rotate は回転後の大きさを TryCreate で検査して、超えると例外を投げるため（#159）。
        var turns = ((quarterTurns % 4) + 4) % 4;
        var turnedSize = turns % 2 == 1 ? new StructureSize(template.Size.Z, template.Size.Y, template.Size.X) : template.Size;
        if (turnedSize.X > StructureLimits.MaxX || turnedSize.Y > StructureLimits.MaxY || turnedSize.Z > StructureLimits.MaxZ
            || template.Cells.Count > StructureLimits.MaxCells)
            return (new PlaceResult(PlaceReason.TooLarge, 0, null, null, 1), null);

        var rotated = StructureRotator.Rotate(template, quarterTurns);

        var registry = world.Registry;
        var cells = rotated.Cells;
        // 座標の加算の前に溢れを検査する。溢れるセルがあれば、折り返して別の場所に書かないよう拒否する（何も書かない）。
        if (cells.Any(c => !FitsInInt(origin.X, c.X) || !FitsInInt(origin.Y, c.Y) || !FitsInInt(origin.Z, c.Z)))
            return (new PlaceResult(PlaceReason.Overflow, 0, null, null, 1), null);

        var positions = new WorldPos[cells.Count];
        for (var i = 0; i < cells.Count; i++)
            positions[i] = new WorldPos(origin.X + cells[i].X, origin.Y + cells[i].Y, origin.Z + cells[i].Z);

        // 検査は項目ごとに全セルを走査し、最初に失敗した項目の理由を返す（書き込みは一切しない）。
        // 順序: OutOfHeight -> ChunkNotLoaded -> Blocked -> UnknownBlock -> InvalidFacing。
        var rejection = Scan(cells, positions, p => p.Y < 0 || p.Y >= Chunk.Height, _ => null, PlaceReason.OutOfHeight)
            ?? Scan(cells, positions, p => world.GetChunk(p.Chunk) is not { ReadOnly: false }, _ => null, PlaceReason.ChunkNotLoaded)
            // 底の保護が有効な床（y=0 の非空気）は、置換可能な石でも書けないので Blocked として事前に拒否する（Issue #516）。
            ?? Scan(cells, positions, p => world.IsFloorLocked(p) || IsBlocked(world, rotated, p, out _), p => BlockNameAt(world, p), PlaceReason.Blocked)
            ?? ScanUnknown(cells, positions, registry)
            ?? (invalidFacing.Count == 0 ? null : FacingRejection(template, quarterTurns, origin, invalidFacing));
        if (rejection is not null) return (rejection, null);

        return (null, new Plan(rotated, positions));
    }

    // Evaluate が通した後の、書く内容。
    private sealed record Plan(StructureTemplate Rotated, WorldPos[] Positions);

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

    // 元テンプレートで範囲外と判定された向きの拒否。報告する座標は、最初の 1 セルだけを同じ回転に通して求める
    // （セルの並びは TryCreate で正規化されるため、回転後の列と添字で対応づけない）。
    private static PlaceResult FacingRejection(StructureTemplate template, int quarterTurns, WorldPos origin,
        IReadOnlyList<StructureCell> invalid)
    {
        var only = new[] { invalid[0] with { Facing = null } };
        if (!StructureTemplate.TryCreate(template.Name, template.Size, only, null, out var one, out var error))
            throw new InvalidOperationException(error);
        var at = StructureRotator.Rotate(one!, quarterTurns).Cells[0];
        var first = new WorldPos(origin.X + at.X, origin.Y + at.Y, origin.Z + at.Z);
        return new PlaceResult(PlaceReason.InvalidFacing, 0, first, null, invalid.Count);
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
