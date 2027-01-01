namespace SandBox.Core;

/// <summary>ブロックの 6 方向。North=-Z, South=+Z, East=+X, West=-X。</summary>
public enum Direction : byte { North, East, South, West, Up, Down }

/// <summary>ブロックの水平な向き。</summary>
public enum Facing : byte { North = 0, East = 1, South = 2, West = 3 }

/// <summary>ブロック内（0〜1）の直方体。</summary>
public readonly record struct Box(Vec3 Min, Vec3 Max);

/// <summary>腕を描く条件。NeighborFacing が null なら向きは問わない。</summary>
public sealed record ArmCondition(string NeighborGroup, Direction Dir, Facing? NeighborFacing);

/// <summary>条件付きのパーツ。When が null なら常に描く。</summary>
public sealed record ShapeArm(ArmCondition? When, Box Part);

/// <summary>接続するブロックの形。</summary>
public sealed record BlockShape(string Group, bool HasFacing, Box Center, IReadOnlyList<ShapeArm> Arms);

/// <summary>視線から設置時の向きを決める（Godot に依存しないので単体テストできる）。</summary>
public static class FacingMath
{
    /// <summary>水平の視線ベクトルから向きを返す。|dx| &gt; |dz| なら東西、それ以外は南北（同値は Z 軸、零ベクトルは北）。</summary>
    /// <summary>NaN や無限大の視線は例外にする（黙って北にしない、#154）。</summary>
    public static Facing FromLook(float dx, float dz)
    {
        if (!float.IsFinite(dx) || !float.IsFinite(dz))
            throw new ArgumentException($"視線の値が有限ではありません: dx={dx}, dz={dz}");
        if (MathF.Abs(dx) > MathF.Abs(dz)) return dx > 0 ? Facing.East : Facing.West;
        return dz > 0 ? Facing.South : Facing.North;
    }

    /// <summary>向きに対応する Y 軸回りの角度（度）。北 0、東 -90、南 -180、西 -270（上から見て時計回り）。</summary>
    public static float YawDegrees(Facing facing) => -90f * (int)facing;

    /// <summary>向きの名前（北・東・南・西）。画面の表示に使う。</summary>
    public static string Name(Facing facing) => facing switch
    {
        Facing.North => "北",
        Facing.East => "東",
        Facing.South => "南",
        _ => "西",
    };

    /// <summary>通常モードの「置く向き」表示の文言。向きを持たないブロックは null（表示しない）。視線（dx, dz）から今このまま置いたときの向きを出す。</summary>
    public static string? PlacementText(bool hasFacing, float dx, float dz)
        => hasFacing && float.IsFinite(dx) && float.IsFinite(dz) ? "置く向き: " + Name(FromLook(dx, dz)) : null;
}
