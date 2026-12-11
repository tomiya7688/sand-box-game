using SandBox.Core;
using Xunit;

namespace Core.Tests;

public class StaticPartsTests
{
    private static Box B(float x0, float x1) => new(new Vec3(x0, 0, 0), new Vec3(x1, 1, 1));
    private static ArmCondition Cond => new("g", Direction.North, null);

    [Fact]
    public void Stairs_CenterAndUnconditionalArms_InOrder()
    {
        var shape = new BlockShape("stairs", true, B(0, 1), new[]
        {
            new ShapeArm(null, B(0.1f, 0.2f)),
            new ShapeArm(Cond, B(0.3f, 0.4f)),
            new ShapeArm(Cond, B(0.5f, 0.6f)),
        });
        Assert.Equal(new[] { B(0, 1), B(0.1f, 0.2f) }, ShapeResolver.StaticParts(shape));
    }

    [Fact]
    public void Fence_AllConditionalArms_OnlyCenter()
    {
        var shape = new BlockShape("fence", false, B(0.4f, 0.6f), new[]
        {
            new ShapeArm(Cond, B(0, 0.1f)),
            new ShapeArm(Cond, B(0.9f, 1)),
        });
        Assert.Equal(new[] { B(0.4f, 0.6f) }, ShapeResolver.StaticParts(shape));
    }

    [Fact]
    public void Windmill_CenterAndTwoUnconditionalArms()
    {
        var shape = new BlockShape("mill", true, B(0.4f, 0.6f), new[]
        {
            new ShapeArm(null, B(0, 0.1f)),
            new ShapeArm(null, B(0.9f, 1)),
        });
        Assert.Equal(new[] { B(0.4f, 0.6f), B(0, 0.1f), B(0.9f, 1) }, ShapeResolver.StaticParts(shape));
    }
}
