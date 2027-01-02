namespace SandBox.Core;

/// <summary>
/// プレイヤーの移動の規則（#532）。デスクトップ（Godot）とブラウザが同じ規則を使う。
/// 今の移動は飛行だけで、重力と当たり判定は無い（歩行は #283）。位置は目（カメラ）の位置。
/// 計算は float で、順序は Godot の Vector3 と同じ。
/// </summary>
public static class FlyMovement
{
    /// <summary>移動の速さ（ブロック/秒）。</summary>
    public const float Speed = 12f;

    /// <summary>
    /// 視点（ラジアン）の前と右の向き。yaw 0 は -Z で正が左回り、pitch は正が見上げ。
    /// Godot の Camera3D の回転 (pitch, yaw, 0) の -Basis.Z と Basis.X に当たる。
    /// </summary>
    public static (Vec3 Forward, Vec3 Right) Axes(float yaw, float pitch)
    {
        float sy = MathF.Sin(yaw), cy = MathF.Cos(yaw), sp = MathF.Sin(pitch), cp = MathF.Cos(pitch);
        return (new Vec3(-sy * cp, sp, -cy * cp), new Vec3(cy, 0f, -sy));
    }

    /// <summary>
    /// delta 秒後の位置。前後は視線の向き（上下を含む）、左右は right、上下は世界の真上。
    /// 合成した向きは長さ 1 にする（斜めでも速くならない）。入力が無ければ position のまま。
    /// </summary>
    public static Vec3 Step(Vec3 position, Vec3 forward, Vec3 right, MoveIntent move, float speed, double delta)
    {
        if (move.IsZero) return position;
        float walk = move.Walk, strafe = move.Strafe, vertical = move.Vertical;
        float x = forward.X * walk + right.X * strafe;
        float y = forward.Y * walk + right.Y * strafe + vertical;
        float z = forward.Z * walk + right.Z * strafe;
        float lengthSquared = x * x + y * y + z * z;
        if (lengthSquared == 0f) return position;
        float length = MathF.Sqrt(lengthSquared);
        x /= length;
        y /= length;
        z /= length;
        float time = (float)delta;
        return new Vec3(position.X + x * speed * time, position.Y + y * speed * time, position.Z + z * speed * time);
    }
}
