namespace SandBox.Core;

/// <summary>ある時刻でのブロックの姿勢。Rotation は度数。</summary>
public readonly record struct AnimationPose(Vec3 Position, Vec3 Rotation, Vec3 Scale);

/// <summary>キーフレームアニメーションを時刻で標本化する（隣り合うキーフレーム間を線形補間）。</summary>
public static class KeyframeSampler
{
    /// <summary>
    /// time 秒の姿勢を返す。Loop なら time を Duration で巻き戻し、そうでなければ先頭・末尾に丸める。
    /// </summary>
    public static AnimationPose Sample(AnimationDefinition def, float time)
    {
        var frames = def.Keyframes;
        if (frames.Count == 0) return new AnimationPose(new Vec3(0, 0, 0), new Vec3(0, 0, 0), new Vec3(1, 1, 1));

        if (def.Loop && def.Duration > 0f)
        {
            time %= def.Duration;
            if (time < 0f) time += def.Duration;
        }

        if (time <= frames[0].Time) return ToPose(frames[0]);
        var last = frames[^1];
        if (time >= last.Time) return ToPose(last);

        for (var i = 1; i < frames.Count; i++)
        {
            var b = frames[i];
            if (time > b.Time) continue;
            var a = frames[i - 1];
            var span = b.Time - a.Time;
            var t = span > 0f ? (time - a.Time) / span : 1f;
            return new AnimationPose(Lerp(a.Position, b.Position, t), Lerp(a.Rotation, b.Rotation, t), Lerp(a.Scale, b.Scale, t));
        }
        return ToPose(last);
    }

    private static AnimationPose ToPose(Keyframe k) => new(k.Position, k.Rotation, k.Scale);

    private static Vec3 Lerp(Vec3 a, Vec3 b, float t) =>
        new(a.X + (b.X - a.X) * t, a.Y + (b.Y - a.Y) * t, a.Z + (b.Z - a.Z) * t);
}
