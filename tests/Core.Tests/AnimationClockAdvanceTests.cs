using SandBox.Core;
using Xunit;

namespace Core.Tests;

// Issue #245: 周回アニメーションの経過時間は Duration で巻き戻し、float が大きくなって止まらないこと。
public class AnimationClockAdvanceTests
{
    private static AnimationDefinition Spin(bool loop) => new("t:spin", 2f, loop, new[]
    {
        new Keyframe(0f, new Vec3(0, 0, 0), new Vec3(0, 0, 0), new Vec3(1, 1, 1)),
        new Keyframe(2f, new Vec3(0, 0, 0), new Vec3(0, 360, 0), new Vec3(1, 1, 1)),
    });

    [Fact]
    public void Loop_WrapsToDuration_AndStaysAdvancing()
    {
        var def = Spin(loop: true);
        var t = 0f;
        // 60fps で 1 日ぶん進めても、時刻は Duration 未満のまま増え続ける（従来は 524288 付近で止まった）。
        for (var i = 0; i < 60 * 60 * 24; i++) t = KeyframeSampler.Advance(def, t, 1f / 60f);
        Assert.InRange(t, 0f, def.Duration);
    }

    [Fact]
    public void Loop_PoseKeepsChanging_AfterLongRun()
    {
        var def = Spin(loop: true);
        var t = 0f;
        for (var i = 0; i < 60 * 60 * 24; i++) t = KeyframeSampler.Advance(def, t, 1f / 60f);
        var before = KeyframeSampler.Sample(def, t).Rotation.Y;
        for (var i = 0; i < 30; i++) t = KeyframeSampler.Advance(def, t, 1f / 60f);
        var after = KeyframeSampler.Sample(def, t).Rotation.Y;
        Assert.NotEqual(before, after, 1);
    }

    [Fact]
    public void NonLoop_AdvancesWithoutWrapping()
    {
        Assert.Equal(1.5f, KeyframeSampler.Advance(Spin(loop: false), 1f, 0.5f), 4);
    }
}
