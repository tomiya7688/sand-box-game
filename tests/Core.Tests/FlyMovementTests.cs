using SandBox.Core;
using Xunit;

namespace SandBox.Core.Tests;

/// <summary>プレイヤーの移動の規則（#532）。デスクトップ（Godot）とブラウザが同じ規則を使う。</summary>
public class FlyMovementTests
{
    private static readonly Vec3 Origin = new(1f, 2f, 3f);

    private static Vec3 Step(float yaw, float pitch, MoveIntent move, double delta = 0.5)
    {
        var (forward, right) = FlyMovement.Axes(yaw, pitch);
        return FlyMovement.Step(Origin, forward, right, move, FlyMovement.Speed, delta);
    }

    private static void Near(Vec3 expected, Vec3 actual)
    {
        Assert.Equal(expected.X, actual.X, 4);
        Assert.Equal(expected.Y, actual.Y, 4);
        Assert.Equal(expected.Z, actual.Z, 4);
    }

    [Fact]
    public void Speed_is_12_blocks_per_second() => Assert.Equal(12f, FlyMovement.Speed);

    [Theory]
    [InlineData(1, 0, 0, 0f, 0f, -6f)]   // 前（yaw 0 は -Z）
    [InlineData(-1, 0, 0, 0f, 0f, 6f)]
    [InlineData(0, 1, 0, 6f, 0f, 0f)]    // 右
    [InlineData(0, -1, 0, -6f, 0f, 0f)]
    [InlineData(0, 0, 1, 0f, 6f, 0f)]    // 上
    [InlineData(0, 0, -1, 0f, -6f, 0f)]
    public void Moves_along_one_axis(int walk, int strafe, int vertical, float dx, float dy, float dz) =>
        Near(new Vec3(Origin.X + dx, Origin.Y + dy, Origin.Z + dz), Step(0, 0, new MoveIntent(walk, strafe, vertical)));

    [Fact]
    public void Diagonal_is_not_faster()
    {
        var p = Step(0, 0, new MoveIntent(1, 1, 1));
        var d = 6f / MathF.Sqrt(3f);
        Near(new Vec3(Origin.X + d, Origin.Y + d, Origin.Z - d), p);
    }

    [Fact]
    public void Forward_follows_the_view_including_pitch()
    {
        // yaw は左回りが正。+90° は西（-X）を向く
        Near(new Vec3(Origin.X - 6f, Origin.Y, Origin.Z), Step(MathF.PI / 2, 0, new MoveIntent(1, 0, 0)));
        var p = Step(0, 0.5f, new MoveIntent(1, 0, 0));
        Near(new Vec3(Origin.X, Origin.Y + 6f * MathF.Sin(0.5f), Origin.Z - 6f * MathF.Cos(0.5f)), p);
    }

    [Fact]
    public void Right_and_up_ignore_pitch()
    {
        Near(new Vec3(Origin.X + 6f, Origin.Y, Origin.Z), Step(0, 1.2f, new MoveIntent(0, 1, 0)));
        Near(new Vec3(Origin.X, Origin.Y + 6f, Origin.Z), Step(0, 1.2f, new MoveIntent(0, 0, 1)));
    }

    [Fact]
    public void No_input_does_not_move() => Assert.Equal(Origin, Step(0.3f, 0.2f, default));
}
