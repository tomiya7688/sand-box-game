namespace SandBox.Core;

/// <summary>形を持つブロックについて、描くパーツ（center と条件を満たした腕）を隣から決める。</summary>
public static class ShapeResolver
{
    /// <summary>
    /// 形が無ければ空。あれば Center、続けて条件を満たす腕を定義の順で返す（ブロック内 0〜1 の座標）。
    /// 向きを持つ形は自分の向きの分だけ時計回りに回す。NeighborFacing は自分の向きからの相対で比べる。
    /// 未読み込みの隣は World.GetBlock が Air を返すので接続なしになる。
    /// hidden のマスは空気として扱う（移動中のブロックの移動先。#5）。
    /// </summary>
    /// <param name="hidden">空気として扱うマスの集合（移動中のブロックの移動先。#5）。null なら隠すマスは無い。</param>
    /// <param name="warnings">警告の出し先。自分の向きの記録が無いときは North で描き、1 件入れる（Issue #72 項目 2）。null なら入れない。</param>
    public static IReadOnlyList<Box> Resolve(World world, WorldPos pos, BlockRegistry registry,
        IReadOnlySet<WorldPos>? hidden = null, List<string>? warnings = null)
    {
        var shape = registry.GetOrMissing(world.GetBlock(pos)).Shape;
        if (shape is null) return Array.Empty<Box>();

        var facing = Facing.North;
        if (shape.HasFacing)
        {
            if (world.GetFacing(pos) is { } ownFacing) facing = ownFacing;
            else warnings?.Add($"向きの記録が無い向き付きブロックを North で描きました: {pos}");
        }
        return ResolveShape(world, pos, shape, facing, registry, hidden);
    }

    /// <summary>形 shape を向き facing で pos に置いたときのパーツ。まだ置いていないブロックの当たり判定にも使う（#283）。</summary>
    public static IReadOnlyList<Box> ResolveShape(World world, WorldPos pos, BlockShape shape, Facing facing, BlockRegistry registry,
        IReadOnlySet<WorldPos>? hidden = null)
    {
        int turns = shape.HasFacing ? (int)facing : 0;
        var parts = new List<Box> { Rotate(shape.Center, turns) };
        foreach (var arm in shape.Arms)
        {
            if (arm.When is null) { AddDistinct(parts, Rotate(arm.Part, turns)); continue; }
            var n = DirectionMath.Offset(pos, RotateDir(arm.When.Dir, turns));
            var nId = hidden is not null && hidden.Contains(n) ? (ushort)0 : world.GetBlock(n);
            var nShape = registry.GetOrMissing(nId).Shape;
            if (nShape?.Group != arm.When.NeighborGroup) continue;
            if (arm.When.NeighborFacing is { } want)
            {
                if (!nShape.HasFacing) continue;
                // 向きの記録が無い隣は条件を満たさない（North とみなさない。読み込みで North を補うので通常は起きない。Issue #72 項目 2）
                if (world.GetFacing(n) is not { } nfFacing) continue;
                int nf = (int)nfFacing;
                if ((nf - turns + 4) % 4 != (int)want) continue;
            }
            AddDistinct(parts, Rotate(arm.Part, turns));
        }
        return parts;
    }

    /// <summary>
    /// 隣に左右されない固定のパーツ（Center と When が無い腕）を定義の順に、向きの回転をかけずに返す。
    /// 動くブロックを AnimatedBlockNode で描くときに使う（向きはノードの Transform で回す）。
    /// </summary>
    public static IReadOnlyList<Box> StaticParts(BlockShape shape)
    {
        var parts = new List<Box> { shape.Center };
        foreach (var arm in shape.Arms)
            if (arm.When is null) AddDistinct(parts, arm.Part);
        return parts;
    }

    /// <summary>同じ箱は 1 つだけ入れる（腕の重複・中心と同じ腕で二重に描かないため。Issue #72 項目 1）。</summary>
    private static void AddDistinct(List<Box> parts, Box b)
    {
        if (!parts.Contains(b)) parts.Add(b);
    }

    /// <summary>水平の向きを時計回りに turns 回進める（上下は不変）。</summary>
    private static Direction RotateDir(Direction d, int turns) =>
        d <= Direction.West ? (Direction)(((int)d + turns) % 4) : d;

    /// <summary>箱を時計回りに turns 回、(x, z) → (1 - z, x) で回す。</summary>
    private static Box Rotate(Box b, int turns)
    {
        for (int i = 0; i < turns; i++)
        {
            float x0 = 1 - b.Max.Z, x1 = 1 - b.Min.Z, z0 = b.Min.X, z1 = b.Max.X;
            b = new Box(new Vec3(x0, b.Min.Y, z0), new Vec3(x1, b.Max.Y, z1));
        }
        return b;
    }
}
