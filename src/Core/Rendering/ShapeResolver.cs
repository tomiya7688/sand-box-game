namespace SandBox.Core;

/// <summary>形を持つブロックについて、描くパーツ（center と条件を満たした腕）を隣から決める。</summary>
public static class ShapeResolver
{
    /// <summary>
    /// 形が無ければ空。あれば Center、続けて条件を満たす腕を定義の順で返す（ブロック内 0〜1 の座標）。
    /// NeighborFacing 付きの条件は不一致として扱う（向きの対応は後続）。
    /// 未読込の隣は World.GetBlock が Air を返すので接続なしになる。
    /// </summary>
    public static IReadOnlyList<Box> Resolve(World world, WorldPos pos, BlockRegistry registry)
    {
        var shape = registry.Get(world.GetBlock(pos)).Shape;
        if (shape is null) return Array.Empty<Box>();

        var parts = new List<Box> { shape.Center };
        foreach (var arm in shape.Arms)
        {
            if (arm.When is null) { parts.Add(arm.Part); continue; }
            if (arm.When.NeighborFacing is not null) continue;
            var n = Offset(pos, arm.When.Dir);
            if (registry.Get(world.GetBlock(n)).Shape?.Group == arm.When.NeighborGroup)
                parts.Add(arm.Part);
        }
        return parts;
    }

    private static WorldPos Offset(WorldPos p, Direction d) => d switch
    {
        Direction.North => p with { Z = p.Z - 1 },
        Direction.South => p with { Z = p.Z + 1 },
        Direction.East => p with { X = p.X + 1 },
        Direction.West => p with { X = p.X - 1 },
        Direction.Up => p with { Y = p.Y + 1 },
        _ => p with { Y = p.Y - 1 },
    };
}
