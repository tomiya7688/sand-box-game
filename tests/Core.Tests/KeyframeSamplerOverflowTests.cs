using SandBox.Core;
using Xunit;

namespace Core.Tests;

// Issue #137: 補間の差 (b - a) が float の上限を超えて ±∞ にならないこと。
// 末尾の許容差は絶対値 1e-4 のままだと短い duration で緩すぎるので、duration に応じて縮める。
public class KeyframeSamplerOverflowTests
{
    [Fact]
    public void LargeOpposingValues_InterpolateWithoutInfinity()
    {
        var def = new AnimationDefinition("base:a", 1f, false, new[]
        {
            new Keyframe(0f, new Vec3(3e38f, 0, 0), new Vec3(0, 0, 0), new Vec3(1, 1, 1)),
            new Keyframe(1f, new Vec3(-3e38f, 0, 0), new Vec3(0, 0, 0), new Vec3(1, 1, 1)),
        });

        var pose = KeyframeSampler.Sample(def, 0.5f);

        Assert.True(float.IsFinite(pose.Position.X));
        Assert.Equal(0f, pose.Position.X, 1);
    }

    [Fact]
    public void LargeOpposingValues_AtQuarter_IsFinite()
    {
        var def = new AnimationDefinition("base:a", 1f, false, new[]
        {
            new Keyframe(0f, new Vec3(3e38f, 0, 0), new Vec3(0, 0, 0), new Vec3(1, 1, 1)),
            new Keyframe(1f, new Vec3(-3e38f, 0, 0), new Vec3(0, 0, 0), new Vec3(1, 1, 1)),
        });

        Assert.True(float.IsFinite(KeyframeSampler.Sample(def, 0.25f).Position.X));
    }

    [Fact]
    public void ShortDuration_RejectsLastKeyframeOffByMoreThanRelativeTolerance()
    {
        // duration 0.01 なので許容差は 1e-5。5e-5 ずれた末尾は拒否する（従来は絶対 1e-4 で通っていた）。
        var def = AnimationJson.Parse(
            "{\"id\":\"t:a\",\"duration\":0.01,\"loop\":true,\"keyframes\":[{\"time\":0},{\"time\":0.00995}]}",
            out var error);

        Assert.Null(def);
        Assert.Contains("duration と一致しません", error);
    }

    [Fact]
    public void ShortDuration_AcceptsExactLastKeyframe()
    {
        var def = AnimationJson.Parse(
            "{\"id\":\"t:a\",\"duration\":0.01,\"loop\":true,\"keyframes\":[{\"time\":0},{\"time\":0.01}]}",
            out var error);

        Assert.NotNull(def);
        Assert.Equal("", error);
    }
}
