namespace SandBox.Core;

/// <summary>計画された 1 マスの移動。</summary>
public sealed record PlannedMove(WorldPos From, WorldPos To, ushort BlockId, int Ticks);

/// <summary>計画された編集。</summary>
public abstract record PlannedEdit;

/// <summary>複数の移動（列の遠い側から先に並べる）。</summary>
public sealed record MoveEdit(IReadOnlyList<PlannedMove> Moves) : PlannedEdit;

/// <summary>ブロックの設置。BlockId 0 はそのマスを消す。</summary>
public sealed record PlaceEdit(WorldPos Pos, ushort BlockId, Facing Facing) : PlannedEdit;

/// <summary>push / retract の作用を、ワールドを書き換えずに計画する。</summary>
public sealed class EffectPlanner
{
    private readonly World _world;

    public EffectPlanner(World world) => _world = world;

    /// <summary>作用を順に計画する。1 つでも失敗すれば null。成功なら（空でもよい）編集の列。ワールドは一切書き換えない。</summary>
    public IReadOnlyList<PlannedEdit>? TryPlan(WorldPos origin, IReadOnlyList<StateEffect> effects)
    {
        var facing = _world.GetFacing(origin) ?? Facing.North;
        var overlay = new Dictionary<WorldPos, ushort>();
        var edits = new List<PlannedEdit>();
        foreach (var effect in effects)
        {
            switch (effect)
            {
                case PushEffect push:
                    if (!PlanPush(origin, facing, push, overlay, edits)) return null;
                    break;
                case RetractEffect retract:
                    PlanRetract(origin, facing, retract, overlay, edits);
                    break;
            }
        }
        return edits;
    }

    private bool PlanPush(WorldPos origin, Facing facing, PushEffect push,
        Dictionary<WorldPos, ushort> overlay, List<PlannedEdit> edits)
    {
        var dir = DirectionMath.Resolve(push.Dir, facing);
        var c1 = DirectionMath.Offset(origin, dir);

        // c1 から空気に当たるまでの列を集める。
        var column = new List<WorldPos>();
        var cell = c1;
        while (true)
        {
            if (!IsLoaded(cell)) return false;
            var id = Read(cell, overlay);
            if (id == 0) break;
            if (!_world.Registry.Get(id).Movable) return false;
            column.Add(cell);
            if (column.Count > push.Limit) return false;
            cell = DirectionMath.Offset(cell, dir);
        }

        if (column.Count > 0)
        {
            var moves = new List<PlannedMove>(column.Count);
            for (int i = column.Count - 1; i >= 0; i--)
            {
                var from = column[i];
                var to = DirectionMath.Offset(from, dir);
                var id = Read(from, overlay);
                moves.Add(new PlannedMove(from, to, id, push.Ticks));
                overlay[to] = id;
                overlay[from] = 0;
            }
            edits.Add(new MoveEdit(moves));
        }

        if (push.Fill != null && _world.Registry.TryIdOf(push.Fill, out var fillId))
        {
            edits.Add(new PlaceEdit(c1, fillId, facing));
            overlay[c1] = fillId;
        }
        return true;
    }

    private void PlanRetract(WorldPos origin, Facing facing, RetractEffect retract,
        Dictionary<WorldPos, ushort> overlay, List<PlannedEdit> edits)
    {
        ushort clearId = 0;
        if (retract.Clear != null && !_world.Registry.TryIdOf(retract.Clear, out clearId)) return;
        var dir = DirectionMath.Resolve(retract.Dir, facing);
        var c1 = DirectionMath.Offset(origin, dir);
        // clear を省いたときは何も消さず、c1 が空気の場合だけ先を引ける。
        if (!IsLoaded(c1) || Read(c1, overlay) != clearId) return;

        if (retract.Clear != null)
        {
            edits.Add(new PlaceEdit(c1, 0, Facing.North));
            overlay[c1] = 0;
        }

        if (retract.Pull != 1) return;
        var c2 = DirectionMath.Offset(c1, dir);
        if (!IsLoaded(c2)) return;
        var id = Read(c2, overlay);
        if (id == 0 || !_world.Registry.Get(id).Movable) return;
        edits.Add(new MoveEdit(new[] { new PlannedMove(c2, c1, id, retract.Ticks) }));
        overlay[c1] = id;
        overlay[c2] = 0;
    }

    private ushort Read(WorldPos p, Dictionary<WorldPos, ushort> overlay)
        => overlay.TryGetValue(p, out var id) ? id : _world.GetBlock(p);

    /// <summary>Y が 0〜255 でチャンクが読込済みなら true。</summary>
    private bool IsLoaded(WorldPos p)
        => p.Y >= 0 && p.Y < Chunk.Height && _world.GetChunk(p.Chunk) is { ReadOnly: false };
}
