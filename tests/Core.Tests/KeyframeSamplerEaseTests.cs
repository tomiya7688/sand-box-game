using SandBox.Core;
using Xunit;

namespace Core.Tests;

public class KeyframeSamplerEaseTests
{
    private static Vec3 V(float x, float y = 0, float z = 0) => new(x, y, z);
    private static readonly Vec3 One = new(1, 1, 1);

    private static AnimationDefinition Two(Ease ease, bool loop = false, float duration = 1f, Vec3? pivot = null) =>
        new("t:a", duration, loop, new[]
        {
            new Keyframe(0f, V(0), V(0), One, ease),
            new Keyframe(duration, V(2), V(0), One),
        }, pivot);

    [Theory]
    [InlineData(Ease.Linear, 0.5f, 1.0f)]
    [InlineData(Ease.In, 0.5f, 0.25f)]
    [InlineData(Ease.Out, 0.5f, 1.75f)]
    [InlineData(Ease.InOut, 0.25f, 0.125f)]
    [InlineData(Ease.InOut, 0.5f, 1.0f)]
    [InlineData(Ease.InOut, 0.75f, 1.875f)]
    public void Ease_CurveValues(Ease ease, float time, float expectedX)
        => Assert.Equal(expectedX, KeyframeSampler.Sample(Two(ease), time).Position.X, 1e-5f);

    [Fact]
    public void FirstKeyframeEase_AppliesToItsSpanOnly()
    {
        var def = new AnimationDefinition("t:a", 1f, false, new[]
        {
            new Keyframe(0f, V(0), V(0), One, Ease.In),
            new Keyframe(0.5f, V(1), V(0), One, Ease.Linear),
            new Keyframe(1f, V(3), V(0), One),
        });
        Assert.Equal(0.125f, KeyframeSampler.Sample(def, 0.25f).Position.X, 1e-5f);
        Assert.Equal(2.0f, KeyframeSampler.Sample(def, 0.75f).Position.X, 1e-5f);
    }

    [Fact]
    public void LastKeyframeEase_IsIgnored()
    {
        var withEase = new AnimationDefinition("t:a", 1f, false, new[]
        {
            new Keyframe(0f, V(0), V(0), One),
            new Keyframe(1f, V(2), V(0), One, Ease.In),
        });
        foreach (var t in new[] { 0f, 0.3f, 0.5f, 1f, 2f })
            Assert.Equal(KeyframeSampler.Sample(Two(Ease.Linear), t), KeyframeSampler.Sample(withEase, t));
    }

    [Fact]
    public void Ease_AppliesToRotationAndScale()
    {
        var def = new AnimationDefinition("t:a", 1f, false, new[]
        {
            new Keyframe(0f, V(0), V(0), One, Ease.Out),
            new Keyframe(1f, V(0), V(0, 90, 0), new Vec3(3, 1, 1)),
        });
        var pose = KeyframeSampler.Sample(def, 0.5f);
        Assert.Equal(78.75f, pose.Rotation.Y, 1e-4f);
        Assert.Equal(2.75f, pose.Scale.X, 1e-5f);
    }

    [Fact]
    public void Loop_WrapsThenEases()
    {
        var def = Two(Ease.In, loop: true, duration: 2f);
        var wrapped = KeyframeSampler.Sample(def, 2.5f);
        Assert.Equal(KeyframeSampler.Sample(def, 0.5f), wrapped);
        Assert.Equal(0.03125f, wrapped.Position.X, 1e-5f);
    }

    [Theory]
    [InlineData(Facing.North)]
    [InlineData(Facing.East)]
    [InlineData(Facing.South)]
    [InlineData(Facing.West)]
    public void Pivot_IsReturnedAsWritten(Facing facing)
    {
        Assert.Equal(new Vec3(0, 0.5f, 0.5f), KeyframeSampler.Sample(Two(Ease.Linear, pivot: new Vec3(0, 0.5f, 0.5f)), 0.5f, facing).Pivot);
        Assert.Equal(new Vec3(0.5f, 0.5f, 0.5f), KeyframeSampler.Sample(Two(Ease.Linear), 0.5f, facing).Pivot);
    }
}
