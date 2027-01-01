using SandBox.Core;
using Xunit;

namespace Core.Tests;

// Issue #118: 時刻が NaN・±∞ のとき、NaN の姿勢を返さず、有限な姿勢を返す。
public class KeyframeSamplerNonFiniteTimeTests
{
    private static AnimationDefinition Door(bool loop) => new("base:door", 1f, loop, new[]
    {
        new Keyframe(0f, new Vec3(0, 0, 0), new Vec3(0, 0, 0), new Vec3(1, 1, 1)),
        new Keyframe(1f, new Vec3(2, 0, 0), new Vec3(0, 90, 0), new Vec3(1, 3, 1)),
    });

    private static void AssertFinite(AnimationPose p)
    {
        Assert.True(float.IsFinite(p.Position.X) && float.IsFinite(p.Position.Y) && float.IsFinite(p.Position.Z));
        Assert.True(float.IsFinite(p.Rotation.X) && float.IsFinite(p.Rotation.Y) && float.IsFinite(p.Rotation.Z));
        Assert.True(float.IsFinite(p.Scale.X) && float.IsFinite(p.Scale.Y) && float.IsFinite(p.Scale.Z));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void NaN_ReturnsFinitePose(bool loop)
    {
        var pose = KeyframeSampler.Sample(Door(loop), float.NaN);
        AssertFinite(pose);
        Assert.Equal(0f, pose.Rotation.Y, 3);
    }

    [Fact]
    public void PositiveInfinity_NonLoop_ClampsToLast()
    {
        var pose = KeyframeSampler.Sample(Door(false), float.PositiveInfinity);
        AssertFinite(pose);
        Assert.Equal(90f, pose.Rotation.Y, 3);
    }

    [Fact]
    public void NegativeInfinity_NonLoop_ClampsToFirst()
    {
        var pose = KeyframeSampler.Sample(Door(false), float.NegativeInfinity);
        AssertFinite(pose);
        Assert.Equal(0f, pose.Rotation.Y, 3);
    }

    [Theory]
    [InlineData(float.PositiveInfinity)]
    [InlineData(float.NegativeInfinity)]
    public void Infinity_Loop_ReturnsFinitePose(float time)
    {
        AssertFinite(KeyframeSampler.Sample(Door(true), time));
    }
}
