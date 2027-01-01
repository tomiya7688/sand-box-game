using SandBox.Core;
using Xunit;

namespace Core.Tests;

// 視点の上下の制限・折り返し・感度の上限（Issue #205）。
public class LookLimitsTests
{
    [Fact]
    public void ClampPitch_limits_looking_past_straight_up_and_down()
    {
        Assert.Equal(LookLimits.MaxPitchRadians, LookLimits.ClampPitch(2.0f, 0f));
        Assert.Equal(-LookLimits.MaxPitchRadians, LookLimits.ClampPitch(-2.0f, 0f));
    }

    [Fact]
    public void ClampPitch_keeps_a_normal_pitch()
    {
        Assert.Equal(0.3f, LookLimits.ClampPitch(0.3f, 0f));
    }

    [Fact]
    public void ClampPitch_NaN_or_infinity_keeps_the_previous_pitch()
    {
        Assert.Equal(0.4f, LookLimits.ClampPitch(float.NaN, 0.4f));
        Assert.Equal(0.4f, LookLimits.ClampPitch(float.PositiveInfinity, 0.4f));
    }

    [Fact]
    public void WrapYaw_keeps_the_yaw_small_after_many_turns()
    {
        float yaw = LookLimits.WrapYaw(1.0e6f, 0f);
        Assert.True(MathF.Abs(yaw) < 2f * MathF.PI);
    }

    [Fact]
    public void WrapYaw_NaN_keeps_the_previous_yaw()
    {
        Assert.Equal(1.25f, LookLimits.WrapYaw(float.NaN, 1.25f));
    }

    [Fact]
    public void ClampSensitivity_caps_a_huge_value()
    {
        Assert.Equal(LookLimits.MaxSensitivity, LookLimits.ClampSensitivity(1.0e30f));
    }

    [Fact]
    public void ClampSensitivity_NaN_or_negative_gives_zero()
    {
        Assert.Equal(0f, LookLimits.ClampSensitivity(float.NaN));
        Assert.Equal(0f, LookLimits.ClampSensitivity(-1f));
    }

    [Fact]
    public void ClampSensitivity_keeps_the_default_sensitivity()
    {
        Assert.Equal(0.003f, LookLimits.ClampSensitivity(0.003f));
    }

    // SetLook(0, 120) の後でも、pitch は上限の 1.5 ラジアンに収まる
    [Fact]
    public void FromDegrees_pitch_past_90_is_limited()
    {
        var (_, pitch) = LookLimits.FromDegrees(0, 120, 0f, 0f);
        Assert.Equal(LookLimits.MaxPitchRadians, pitch);
    }

    [Fact]
    public void FromDegrees_NaN_changes_nothing()
    {
        var (yaw, pitch) = LookLimits.FromDegrees(double.NaN, 0, 0.5f, 0.2f);
        Assert.Equal(0.5f, yaw);
        Assert.Equal(0.2f, pitch);
    }

    [Fact]
    public void FromDegrees_normal_values_convert_to_radians()
    {
        var (yaw, pitch) = LookLimits.FromDegrees(90, 0, 0f, 0f);
        Assert.Equal(MathF.PI / 2f, yaw, 5);
        Assert.Equal(0f, pitch, 5);
    }
}
