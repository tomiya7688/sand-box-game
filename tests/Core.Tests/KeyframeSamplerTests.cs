using SandBox.Core;
using Xunit;

namespace Core.Tests;

public class KeyframeSamplerTests
{
    private static AnimationDefinition DoorOpen(bool loop = false) => new("base:door_open", 1.0f, loop, new[]
    {
        new Keyframe(0f, new Vec3(0, 0, 0), new Vec3(0, 0, 0), new Vec3(1, 1, 1)),
        new Keyframe(1f, new Vec3(2, 0, 0), new Vec3(0, 90, 0), new Vec3(1, 3, 1)),
    });

    [Fact]
    public void AtHalf_RotationYIs45()
    {
        var pose = KeyframeSampler.Sample(DoorOpen(), 0.5f);
        Assert.Equal(45f, pose.Rotation.Y, 3);
        Assert.Equal(1f, pose.Position.X, 3);
        Assert.Equal(2f, pose.Scale.Y, 3);
    }

    [Fact]
    public void NonLoop_ClampsToLastKeyframe()
    {
        var pose = KeyframeSampler.Sample(DoorOpen(), 5f);
        Assert.Equal(90f, pose.Rotation.Y, 3);
        Assert.Equal(3f, pose.Scale.Y, 3);
    }

    [Fact]
    public void NegativeTime_ClampsToFirstKeyframe()
    {
        Assert.Equal(0f, KeyframeSampler.Sample(DoorOpen(), -1f).Rotation.Y, 3);
    }

    [Fact]
    public void Loop_WrapsTimeModuloDuration()
    {
        var pose = KeyframeSampler.Sample(DoorOpen(loop: true), 1.5f);
        Assert.Equal(45f, pose.Rotation.Y, 3);
    }

    [Fact]
    public void MultiSegment_InterpolatesWithinCorrectSegment()
    {
        var def = new AnimationDefinition("base:a", 2f, false, new[]
        {
            new Keyframe(0f, new Vec3(0, 0, 0), new Vec3(0, 0, 0), new Vec3(1, 1, 1)),
            new Keyframe(1f, new Vec3(0, 0, 0), new Vec3(0, 10, 0), new Vec3(1, 1, 1)),
            new Keyframe(2f, new Vec3(0, 0, 0), new Vec3(0, 30, 0), new Vec3(1, 1, 1)),
        });
        Assert.Equal(20f, KeyframeSampler.Sample(def, 1.5f).Rotation.Y, 3);
    }
}
