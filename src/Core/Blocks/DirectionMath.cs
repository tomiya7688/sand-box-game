namespace SandBox.Core;

/// <summary>条件で使う方向。絶対 6 方向と、自分の向きに対する相対 4 方向。</summary>
public enum NeighborDir : byte { North, East, South, West, Up, Down, Front, Back, Left, Right }

/// <summary>方向の解決と座標のずらし。</summary>
public static class DirectionMath
{
    /// <summary>絶対方向はそのまま返し、相対方向は向きに合わせて回す（front = 向き、right = +1、back = +2、left = +3）。</summary>
    public static Direction Resolve(NeighborDir dir, Facing facing)
    {
        int f = (int)facing;
        return dir switch
        {
            NeighborDir.North => Direction.North,
            NeighborDir.East => Direction.East,
            NeighborDir.South => Direction.South,
            NeighborDir.West => Direction.West,
            NeighborDir.Up => Direction.Up,
            NeighborDir.Down => Direction.Down,
            NeighborDir.Front => (Direction)f,
            NeighborDir.Right => (Direction)((f + 1) % 4),
            NeighborDir.Back => (Direction)((f + 2) % 4),
            NeighborDir.Left => (Direction)((f + 3) % 4),
            _ => throw new ArgumentOutOfRangeException(nameof(dir), dir, "範囲外の方向です。"),
        };
    }

    /// <summary>方向へ 1 ブロック進んだ座標。int の範囲を超えるときは <see cref="System.OverflowException"/>。</summary>
    public static WorldPos Offset(WorldPos p, Direction d) => d switch
    {
        Direction.North => p with { Z = checked(p.Z - 1) },
        Direction.South => p with { Z = checked(p.Z + 1) },
        Direction.East => p with { X = checked(p.X + 1) },
        Direction.West => p with { X = checked(p.X - 1) },
        Direction.Up => p with { Y = checked(p.Y + 1) },
        _ => p with { Y = checked(p.Y - 1) },
    };
}
