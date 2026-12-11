using Godot;
using SandBox.Core;

namespace SandBox.GodotLayer;

/// <summary>Core の KeyframeSampler の結果を Godot の Transform3D にする薄い変換。補間そのものは Core 側。</summary>
public static class KeyframePlayer
{
    private static Basis RotY(float yawDegrees) => new(Vector3.Up, Mathf.DegToRad(yawDegrees));

    /// <summary>
    /// time 秒の姿勢を、ブロック中心 center を基準とした Transform3D で返す。
    /// basis = RotY(Yaw) * Euler(Rotation) * Scale、
    /// origin = center + Position + RotY(Yaw) * (Pivot - 0.5) - basis * (Pivot - 0.5)。
    /// Position は Core で向きの分だけ回してある。Rotation・Scale・Pivot は北向き基準のまま。
    /// </summary>
    public static Transform3D Evaluate(AnimationDefinition def, float time, Vector3 center, Facing facing)
    {
        var pose = KeyframeSampler.Sample(def, time, facing);
        var euler = new Vector3(
            Mathf.DegToRad(pose.Rotation.X),
            Mathf.DegToRad(pose.Rotation.Y),
            Mathf.DegToRad(pose.Rotation.Z));
        var yaw = RotY(pose.YawDegrees);
        var basis = yaw * Basis.FromEuler(euler).Scaled(new Vector3(pose.Scale.X, pose.Scale.Y, pose.Scale.Z));
        var pivot = new Vector3(pose.Pivot.X - 0.5f, pose.Pivot.Y - 0.5f, pose.Pivot.Z - 0.5f);
        var position = new Vector3(pose.Position.X, pose.Position.Y, pose.Position.Z);
        return new Transform3D(basis, center + position + yaw * pivot - basis * pivot);
    }

    /// <summary>アニメーション未再生のときの姿勢。向きの回転だけをかける。</summary>
    public static Transform3D Rest(Vector3 center, Facing facing) =>
        new(RotY(FacingMath.YawDegrees(facing)), center);
}
