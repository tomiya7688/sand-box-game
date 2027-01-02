namespace SandBox.Core;

/// <summary>
/// アニメーションの姿勢（<see cref="AnimationPose"/>）を点と向きに適用する。当たり判定とブラウザ版の描画が使う。
/// Godot の KeyframePlayer.Evaluate と同じ変換（拡大 → Z・X・Y の順の回転 → 向き、軸は Pivot）。
/// </summary>
public static class PoseTransform
{
    /// <summary>マス内の点（0〜1）を、姿勢を適用した後のマス内の座標にする。</summary>
    public static (double X, double Y, double Z) Point(in AnimationPose pose, double x, double y, double z)
    {
        double px = pose.Pivot.X - 0.5, py = pose.Pivot.Y - 0.5, pz = pose.Pivot.Z - 0.5;
        var pivot = RotateY(px, py, pz, pose.YawDegrees);
        var turned = Basis(pose, px, py, pz);
        var q = Basis(pose, x - 0.5, y - 0.5, z - 0.5);
        return (q.X + pose.Position.X + pivot.X - turned.X + 0.5,
            q.Y + pose.Position.Y + pivot.Y - turned.Y + 0.5,
            q.Z + pose.Position.Z + pivot.Z - turned.Z + 0.5);
    }

    /// <summary>向き（面の法線）を回す。拡大は含めない。</summary>
    public static (double X, double Y, double Z) Direction(in AnimationPose pose, double x, double y, double z)
    {
        var r = Rotated(pose, x, y, z);
        return RotateY(r.X, r.Y, r.Z, pose.YawDegrees);
    }

    /// <summary>アニメーションを一度も再生していないときの姿勢（向きの回転だけ）。</summary>
    public static AnimationPose Rest(Facing facing) =>
        new(new Vec3(0, 0, 0), new Vec3(0, 0, 0), new Vec3(1, 1, 1), AnimationDefinition.DefaultPivot, FacingMath.YawDegrees(facing));

    private static (double X, double Y, double Z) Basis(in AnimationPose pose, double x, double y, double z)
    {
        var r = Rotated(pose, x * pose.Scale.X, y * pose.Scale.Y, z * pose.Scale.Z);
        return RotateY(r.X, r.Y, r.Z, pose.YawDegrees);
    }

    // Godot の Basis.FromEuler の既定（YXZ）: Z、X、Y の順に回す
    private static (double X, double Y, double Z) Rotated(in AnimationPose pose, double x, double y, double z)
    {
        (x, y) = Rotate(x, y, pose.Rotation.Z);
        (y, z) = Rotate(y, z, pose.Rotation.X);
        return RotateY(x, y, z, pose.Rotation.Y);
    }

    private static (double A, double B) Rotate(double a, double b, double degrees)
    {
        var r = degrees * Math.PI / 180;
        return (a * Math.Cos(r) - b * Math.Sin(r), a * Math.Sin(r) + b * Math.Cos(r));
    }

    private static (double X, double Y, double Z) RotateY(double x, double y, double z, double degrees)
    {
        var (rz, rx) = Rotate(z, x, degrees);
        return (rx, y, rz);
    }
}
