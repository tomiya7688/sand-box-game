using SandBox.Core;
using Xunit;

namespace Core.Tests;

// 移動キーの押下状態と向き（#136 フォーカス喪失で押下が残る、#225 Space と Shift の同時押し）。
public class MovementKeysTests
{
    [Fact]
    public void NothingHeld_IsZeroMovement()
    {
        Assert.True(new MovementKeys().Intent().IsZero);
    }

    [Theory]
    [InlineData(MoveKey.Forward, 1, 0, 0)]
    [InlineData(MoveKey.Back, -1, 0, 0)]
    [InlineData(MoveKey.Right, 0, 1, 0)]
    [InlineData(MoveKey.Left, 0, -1, 0)]
    [InlineData(MoveKey.Up, 0, 0, 1)]
    [InlineData(MoveKey.Down, 0, 0, -1)]
    public void SingleKey_GivesItsAxisDirection(MoveKey key, int walk, int strafe, int vertical)
    {
        var keys = new MovementKeys();
        keys.Set(key, true);
        Assert.Equal(new MoveIntent(walk, strafe, vertical), keys.Intent());
    }

    [Fact]
    public void ReleasingAKey_RemovesItsDirection()
    {
        var keys = new MovementKeys();
        keys.Set(MoveKey.Forward, true);
        keys.Set(MoveKey.Forward, false);
        Assert.True(keys.Intent().IsZero);
    }

    [Fact]
    public void Clear_ReleasesEveryHeldKey()
    {
        // #136: フォーカスを外すと離しが届かないため、Clear で全部離した扱いにする。
        var keys = new MovementKeys();
        keys.Set(MoveKey.Forward, true);
        keys.Set(MoveKey.Right, true);
        keys.Set(MoveKey.Up, true);

        keys.Clear();

        Assert.True(keys.Intent().IsZero);
        Assert.False(keys.IsHeld(MoveKey.Forward));
    }

    [Fact]
    public void AfterClear_AKeyPressedAgainIsHeldAgain()
    {
        var keys = new MovementKeys();
        keys.Set(MoveKey.Left, true);
        keys.Clear();
        keys.Set(MoveKey.Left, true);
        Assert.Equal(-1, keys.Intent().Strafe);
    }

    [Fact]
    public void SpaceAndShiftTogether_CancelOut()
    {
        // #225: 上昇と下降が打ち消し合う。これを仕様とする（Shift を優先しない）。
        var keys = new MovementKeys();
        keys.Set(MoveKey.Up, true);
        keys.Set(MoveKey.Down, true);
        Assert.Equal(0, keys.Intent().Vertical);
    }

    [Fact]
    public void OppositeWalkKeys_CancelOut()
    {
        var keys = new MovementKeys();
        keys.Set(MoveKey.Forward, true);
        keys.Set(MoveKey.Back, true);
        Assert.Equal(0, keys.Intent().Walk);
    }

    [Fact]
    public void DiagonalWalkAndStrafe_KeepBothAxes()
    {
        var keys = new MovementKeys();
        keys.Set(MoveKey.Forward, true);
        keys.Set(MoveKey.Right, true);
        Assert.Equal(new MoveIntent(1, 1, 0), keys.Intent());
    }
}
