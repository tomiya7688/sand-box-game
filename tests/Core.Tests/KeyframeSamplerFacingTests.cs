using SandBox.Core;
using Xunit;

namespace Core.Tests;

public class KeyframeSamplerFacingTests
{
    private static AnimationDefinition At(Vec3 pos) => new("t:a", 1f, false, new[]
    {
        new Keyframe(0f, pos, new Vec3(0, 30, 0), new Vec3(1, 2, 1)),
        new Keyframe(1f, pos, new Vec3(0, 30, 0), new Vec3(1, 2, 1)),
    });

    [Theory]
    [InlineData(Facing.North, 0f, 0f, -1f, 0f)]
    [InlineData(Facing.East, 1f, 0f, 0f, -90f)]
    [InlineData(Facing.South, 0f, 0f, 1f, -180f)]
    [InlineData(Facing.West, -1f, 0f, 0f, -270f)]
    public void Sample_RotatesPositionAndSetsYaw(Facing facing, float x, float y, float z, float yaw)
    {
        var pose = KeyframeSampler.Sample(At(new Vec3(0, 0, -1)), 0.5f, facing);
        Assert.Equal(new Vec3(x, y, z), pose.Position);
        Assert.Equal(yaw, pose.YawDegrees);
        Assert.Equal(new Vec3(0, 30, 0), pose.Rotation);
        Assert.Equal(new Vec3(1, 2, 1), pose.Scale);
    }

    // #156 項目 3: 範囲外の向きは回転数を黙って変えず、例外にする（Facing は 0〜3 のみ）
    [Theory]
    [InlineData(4)]
    [InlineData(7)]
    [InlineData(-1)]
    public void Sample_OutOfRangeFacing_Throws(int raw)
    {
        var def = At(new Vec3(0, 0, -1));
        var ex = Assert.Throws<ArgumentOutOfRangeException>(() =>
            KeyframeSampler.Sample(def, 0.5f, (Facing)raw));
        Assert.Equal("facing", ex.ParamName);
    }

    [Fact]
    public void Sample_KeepsYComponent()
    {
        var pose = KeyframeSampler.Sample(At(new Vec3(0, 2, -1)), 0.5f, Facing.East);
        Assert.Equal(new Vec3(1, 2, 0), pose.Position);
    }

    [Fact]
    public void Sample_WithoutFacing_EqualsNorth()
    {
        var def = At(new Vec3(1, 2, 3));
        foreach (var t in new[] { -1f, 0f, 0.4f, 1f, 3f })
            Assert.Equal(KeyframeSampler.Sample(def, t, Facing.North), KeyframeSampler.Sample(def, t));
    }
}
