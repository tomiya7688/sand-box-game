using System;
using SandBox.Core;
using Xunit;

namespace Core.Tests;

public class LayerLockTests
{
    private const double Reach = 8.0;

    [Fact]
    public void Lock_SetsTheLayer_AndUnlockClearsIt()
    {
        var lk = new LayerLock();
        Assert.False(lk.Enabled);
        Assert.Null(lk.Describe());

        lk.Lock(70);
        Assert.Equal(70, lk.Layer);
        Assert.True(lk.Enabled);
        Assert.Equal("高さ固定: 層 Y=70", lk.Describe());

        // 固定中の Lock は層の移し替え（解除ではない）
        lk.Lock(12);
        Assert.Equal(12, lk.Layer);

        lk.Unlock();
        Assert.Null(lk.Layer);
        Assert.False(lk.Enabled);
        lk.Unlock(); // 固定していないときの解除は何もしない
        Assert.Null(lk.Layer);
    }

    [Fact]
    public void Crossing_StraightDown_ReturnsCellOnLayerBelowEye()
    {
        // 視点は (0.5, 10.5, 0.5) で真下を見る。層 5 の中心（Y = 5.5）を切るのは (0, 5, 0)、距離は 5
        var c = LayerLock.Crossing(new Vec3(0.5f, 10.5f, 0.5f), new Vec3(0, -1, 0), 5, Reach);

        Assert.NotNull(c);
        Assert.Equal(new WorldPos(0, 5, 0), c!.Value.Cell);
        Assert.Equal(5.0, c.Value.Distance, 6);
    }

    [Fact]
    public void Crossing_Diagonal_FollowsTheRayToTheLayerCenter()
    {
        // 斜めに下へ。長さ 1 の方向で、層 5 の中心（Y = 5.5）まで 5√2 進む。x は 0.5 + 5 = 5.5 → 5、z は 0.5 → 0
        var d = 1 / Math.Sqrt(2);
        var c = LayerLock.Crossing(new Vec3(0.5f, 10.5f, 0.5f), new Vec3((float)d, (float)-d, 0), 5, Reach);

        Assert.NotNull(c);
        Assert.Equal(new WorldPos(5, 5, 0), c!.Value.Cell);
        Assert.Equal(5 * Math.Sqrt(2), c.Value.Distance, 5);
    }

    [Fact]
    public void Crossing_NonUnitDirection_DistanceIsMeasuredInBlocks()
    {
        // 方向の長さが 2 でも、距離はブロック単位で返す（長さ 1 に直してから数える）
        var c = LayerLock.Crossing(new Vec3(0.5f, 10.5f, 0.5f), new Vec3(0, -2, 0), 5, Reach);

        Assert.NotNull(c);
        Assert.Equal(5.0, c!.Value.Distance, 6);
    }

    [Fact]
    public void Crossing_HorizontalView_HasNoLayerCrossing()
    {
        Assert.Null(LayerLock.Crossing(new Vec3(0.5f, 10.5f, 0.5f), new Vec3(1, 0, 0), 5, Reach));
    }

    [Fact]
    public void Crossing_LayerBehindTheView_IsNull()
    {
        // 下を見ているのに、上の層を指定した → 交点は後ろ
        Assert.Null(LayerLock.Crossing(new Vec3(0.5f, 10.5f, 0.5f), new Vec3(0, -1, 0), 12, Reach));
        // 上を見ているのに、下の層を指定した
        Assert.Null(LayerLock.Crossing(new Vec3(0.5f, 10.5f, 0.5f), new Vec3(0, 1, 0), 5, Reach));
    }

    [Fact]
    public void Crossing_BeyondReach_IsNull()
    {
        // 距離は 5。到達距離 4.99 では届かない、5 ちょうどは届く
        Assert.Null(LayerLock.Crossing(new Vec3(0.5f, 10.5f, 0.5f), new Vec3(0, -1, 0), 5, 4.99));
        Assert.NotNull(LayerLock.Crossing(new Vec3(0.5f, 10.5f, 0.5f), new Vec3(0, -1, 0), 5, 5.0));
    }

    [Fact]
    public void Crossing_NonFiniteInput_IsNull()
    {
        Assert.Null(LayerLock.Crossing(new Vec3(float.NaN, 10.5f, 0.5f), new Vec3(0, -1, 0), 5, Reach));
    }
}

/// <summary>#75: 高さ固定の表示は、ヒント行（Describe）だけに出す。切り替えの一言と二重にしない。</summary>
public class LayerLockHudTests
{
    [Fact]
    public void ToggleMessage_WhenLocked_IsNull_BecauseTheHintLineAlreadyShowsTheLayer()
    {
        Assert.Null(LayerLock.ToggleMessage(lockedAfter: true));
    }

    [Fact]
    public void ToggleMessage_WhenUnlocked_SaysOff()
    {
        Assert.Equal("高さ固定: オフ", LayerLock.ToggleMessage(lockedAfter: false));
    }

    [Fact]
    public void ToggleMessage_NeverRepeatsTheHintLine()
    {
        var lk = new LayerLock();
        lk.Lock(10);
        var hint = lk.Describe();
        Assert.NotNull(hint);
        Assert.Null(LayerLock.ToggleMessage(lk.Enabled));
        Assert.Equal("高さ固定: 層 Y=10", hint);
    }
}
