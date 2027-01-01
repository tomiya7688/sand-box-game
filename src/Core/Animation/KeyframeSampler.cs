namespace SandBox.Core;

/// <summary>
/// ある時刻でのブロックの姿勢。Rotation は度数。Position は向きの分だけ回してある。
/// Rotation・Scale・Pivot は北向き基準のまま。YawDegrees は全体を向きで回す Y 軸の角度（度）。
/// </summary>
public readonly record struct AnimationPose(Vec3 Position, Vec3 Rotation, Vec3 Scale, Vec3 Pivot, float YawDegrees);

/// <summary>キーフレームアニメーションを時刻で標本化する（隣り合うキーフレーム間を線形補間）。</summary>
public static class KeyframeSampler
{
    /// <summary>
    /// time 秒の姿勢を返す。Loop なら time を Duration で巻き戻し、そうでなければ先頭・末尾に丸める。
    /// </summary>
    public static AnimationPose Sample(AnimationDefinition def, float time) => Sample(def, time, Facing.North);

    /// <summary>
    /// 経過時間を delta 秒進める。周回するアニメーションは Duration で巻き戻す。
    /// 巻き戻さないと float が大きくなって増えなくなり、約 4.8 日でループが止まる（Issue #245）。
    /// </summary>
    public static float Advance(AnimationDefinition def, float time, float delta)
    {
        var next = time + delta;
        if (!def.Loop || def.Duration <= 0f || !float.IsFinite(next)) return next;
        next %= def.Duration;
        return next < 0f ? next + def.Duration : next;
    }

    /// <summary>向きつきの標本化。Position の (x, z) を向きの回転数だけ (x, z) → (-z, x) で回す。</summary>
    /// <remarks>向きは 0〜3 の範囲に限る。範囲外は回転数が黙って変わるので ArgumentOutOfRangeException（#156）。</remarks>
    public static AnimationPose Sample(AnimationDefinition def, float time, Facing facing)
    {
        if ((int)facing < 0 || (int)facing > 3)
            throw new ArgumentOutOfRangeException(nameof(facing), facing, $"範囲外の向きです: {(int)facing}");
        var p = SampleNorth(def, time);
        var pos = p.Position;
        for (var i = 0; i < (int)facing; i++) pos = new Vec3(-pos.Z, pos.Y, pos.X);
        return p with { Position = pos, YawDegrees = FacingMath.YawDegrees(facing) };
    }

    private static AnimationPose SampleNorth(AnimationDefinition def, float time)
    {
        var frames = def.Keyframes;
        var pivot = def.Pivot;
        if (frames.Count == 0) return new AnimationPose(new Vec3(0, 0, 0), new Vec3(0, 0, 0), new Vec3(1, 1, 1), pivot, 0f);

        // 時刻が NaN、または周回中の無限大は姿勢を決められないので先頭の姿勢にする（Issue #118）。
        // 周回しない ±∞ は下の端への丸めで有限な姿勢になる。
        if (float.IsNaN(time) || (def.Loop && float.IsInfinity(time))) return ToPose(frames[0], pivot);

        if (def.Loop && def.Duration > 0f)
        {
            time %= def.Duration;
            if (time < 0f) time += def.Duration;
        }

        if (time <= frames[0].Time) return ToPose(frames[0], pivot);
        var last = frames[^1];
        if (time >= last.Time) return ToPose(last, pivot);

        for (var i = 1; i < frames.Count; i++)
        {
            var b = frames[i];
            if (time > b.Time) continue;
            var a = frames[i - 1];
            var span = b.Time - a.Time;
            var t = span > 0f ? (time - a.Time) / span : 1f;
            t = Apply(a.Ease, t);
            return new AnimationPose(Lerp(a.Position, b.Position, t), Lerp(a.Rotation, b.Rotation, t), Lerp(a.Scale, b.Scale, t), pivot, 0f);
        }
        return ToPose(last, pivot);
    }

    private static AnimationPose ToPose(Keyframe k, Vec3 pivot) => new(k.Position, k.Rotation, k.Scale, pivot, 0f);

    private static float Apply(Ease ease, float t) => ease switch
    {
        Ease.In => t * t * t,
        Ease.Out => 1f - MathF.Pow(1f - t, 3),
        Ease.InOut => t < 0.5f ? 4f * t * t * t : 1f - MathF.Pow(-2f * t + 2f, 3) / 2f,
        _ => t,
    };

    // 差 (b - a) を取らない形にする。差が float の上限を超えて無限大になるのを防ぐ（Issue #137）。
    private static Vec3 Lerp(Vec3 a, Vec3 b, float t)
    {
        var u = 1f - t;
        return new(a.X * u + b.X * t, a.Y * u + b.Y * t, a.Z * u + b.Z * t);
    }
}
