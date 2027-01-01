using SandBox.Core;
using Xunit;

namespace Core.Tests;

// Issue #156: loop の末尾→先頭の区間は補間されないので、姿勢が違うときは警告を出す（挙動は変えない）。
// 空の keyframes を直接登録しても静止姿勢で黙らないよう、登録時に拒否する。
public class AnimationLoopSeamAndEmptyRegisterTests
{
    [Fact]
    public void Loop_WithDifferentFirstAndLastPose_WarnsAboutSeam()
    {
        var notes = new List<string>();
        var def = AnimationJson.Parse(
            "{\"id\":\"t:a\",\"duration\":1,\"loop\":true,\"keyframes\":[{\"time\":0,\"position\":[0,0,0]},{\"time\":1,\"position\":[1,0,0]}]}",
            out var error, notes);

        Assert.NotNull(def);
        Assert.Equal("", error);
        Assert.Contains(notes, n => n.Contains("周回") && n.Contains("跳"));
    }

    [Fact]
    public void Loop_WithSameFirstAndLastPose_NoSeamWarning()
    {
        var notes = new List<string>();
        var def = AnimationJson.Parse(
            "{\"id\":\"t:a\",\"duration\":1,\"loop\":true,\"keyframes\":[{\"time\":0,\"position\":[0,0,0]},{\"time\":0.5,\"position\":[1,0,0]},{\"time\":1,\"position\":[0,0,0]}]}",
            out var error, notes);

        Assert.NotNull(def);
        Assert.DoesNotContain(notes, n => n.Contains("周回"));
    }

    // 0 度と 360 度は同じ姿勢なので、周回の境目の警告を出さない（windmill_spin.json の形）。
    [Fact]
    public void Loop_RotationDiffersByFullTurn_NoSeamWarning()
    {
        var notes = new List<string>();
        AnimationJson.Parse(
            "{\"id\":\"t:a\",\"duration\":4,\"loop\":true,\"keyframes\":[{\"time\":0,\"rotation\":[0,0,0]},{\"time\":4,\"rotation\":[0,0,360]}]}",
            out _, notes);

        Assert.DoesNotContain(notes, n => n.Contains("周回"));
    }

    [Fact]
    public void NonLoop_WithDifferentFirstAndLastPose_NoSeamWarning()
    {
        var notes = new List<string>();
        AnimationJson.Parse(
            "{\"id\":\"t:a\",\"duration\":1,\"keyframes\":[{\"time\":0,\"position\":[0,0,0]},{\"time\":1,\"position\":[1,0,0]}]}",
            out _, notes);

        Assert.DoesNotContain(notes, n => n.Contains("周回"));
    }

    [Fact]
    public void Register_EmptyKeyframes_IsRejected()
    {
        var reg = new AnimationRegistry();
        Assert.Throws<ArgumentException>(() =>
            reg.Register(new AnimationDefinition("t:a", 1f, false, Array.Empty<Keyframe>())));
        Assert.Equal(0, reg.Count);
    }
}

