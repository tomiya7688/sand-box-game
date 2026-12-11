namespace SandBox.Core;

/// <summary>
/// 位置の処理順。Y、Z、X の昇順（負の座標も数値順）。
/// BehaviorEngine が同じティックの中の処理順を固定するために使う。
/// </summary>
public sealed class WorldPosOrder : IComparer<WorldPos>
{
    public static readonly WorldPosOrder Instance = new();

    public int Compare(WorldPos a, WorldPos b)
    {
        int c = a.Y.CompareTo(b.Y);
        if (c != 0) return c;
        c = a.Z.CompareTo(b.Z);
        if (c != 0) return c;
        return a.X.CompareTo(b.X);
    }
}
