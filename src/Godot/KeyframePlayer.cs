using Godot;
using SandBox.Core;

namespace SandBox.GodotLayer;

/// <summary>Core の KeyframeSampler の結果を Godot の Transform3D にする薄い変換。補間そのものは Core 側。</summary>
public static class KeyframePlayer
{
    /// <summary>time 秒の姿勢を、origin を基準とした Transform3D で返す。回転は度数から変換する。</summary>
    public static Transform3D Evaluate(AnimationDefinition def, float time, Vector3 origin)
    {
        var pose = KeyframeSampler.Sample(def, time);
        var rot = new Vector3(
            Mathf.DegToRad(pose.Rotation.X),
            Mathf.DegToRad(pose.Rotation.Y),
            Mathf.DegToRad(pose.Rotation.Z));
        var basis = Basis.FromEuler(rot).Scaled(new Vector3(pose.Scale.X, pose.Scale.Y, pose.Scale.Z));
        return new Transform3D(basis, origin + new Vector3(pose.Position.X, pose.Position.Y, pose.Position.Z));
    }
}
