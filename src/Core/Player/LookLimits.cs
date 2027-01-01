namespace SandBox.Core;

/// <summary>
/// 視点（yaw・pitch）と感度の上下の制限（Issue #205）。Godot に依存しないので単体テストできる。
/// マウスでもスクリプトでも同じ制限を通す。有限でない値は、直前の有限な値を保つ。
/// </summary>
public static class LookLimits
{
    /// <summary>見上げ・見下ろしの上限（ラジアン、約 86°）。これを超えると画面が逆さまになる。</summary>
    public const float MaxPitchRadians = 1.5f;

    /// <summary>マウス感度の上限（1 ピクセルあたりのラジアン）。これを超えると視点が速すぎて扱えない。</summary>
    public const float MaxSensitivity = 0.05f;

    private const float TwoPi = 2f * MathF.PI;

    /// <summary>pitch を ±MaxPitchRadians に収める。有限でなければ previousPitch を返す。</summary>
    public static float ClampPitch(float pitch, float previousPitch) =>
        float.IsFinite(pitch) ? Math.Clamp(pitch, -MaxPitchRadians, MaxPitchRadians) : previousPitch;

    /// <summary>yaw を (-2π, 2π) に折り返す（長く回しても値が大きくならず、float の精度が落ちない）。有限でなければ previousYaw を返す。</summary>
    public static float WrapYaw(float yaw, float previousYaw) =>
        float.IsFinite(yaw) ? yaw % TwoPi : previousYaw;

    /// <summary>感度を 0 〜 MaxSensitivity に収める。有限でなければ 0（回らない）。</summary>
    public static float ClampSensitivity(float sensitivity) =>
        float.IsFinite(sensitivity) ? Math.Clamp(sensitivity, 0f, MaxSensitivity) : 0f;

    /// <summary>
    /// 度で与えた視点を、制限を通したラジアンにする。yaw または pitch が有限でなければ、何も変えない（直前の視点のまま）。
    /// </summary>
    public static (float Yaw, float Pitch) FromDegrees(double yawDegrees, double pitchDegrees, float previousYaw, float previousPitch)
    {
        if (!double.IsFinite(yawDegrees) || !double.IsFinite(pitchDegrees)) return (previousYaw, previousPitch);
        float yaw = WrapYaw((float)(yawDegrees * Math.PI / 180.0), previousYaw);
        float pitch = ClampPitch((float)(pitchDegrees * Math.PI / 180.0), previousPitch);
        return (yaw, pitch);
    }
}
