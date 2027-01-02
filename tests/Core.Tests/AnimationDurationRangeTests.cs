using SandBox.Core;
using Xunit;

namespace Core.Tests;

// Issue #107: duration の極端な値（1e-30 や 1e38）は黙って壊れるので、読み込み時に拒否する。
// 範囲は AnimationJson.MinDuration〜MaxDuration（既存の mod の値 0.2〜4.0 を含む）。
public class AnimationDurationRangeTests
{
    private static string Json(string duration, bool loop = false) =>
        "{\"id\":\"t:a\",\"duration\":" + duration + ",\"loop\":" + (loop ? "true" : "false") +
        ",\"keyframes\":[{\"time\":0},{\"time\":" + duration + "}]}";

    [Theory]
    [InlineData("1e-30")]
    [InlineData("0.005")]
    public void TooShortDuration_IsRejected_EvenWhenLoop(string duration)
    {
        var def = AnimationJson.Parse(Json(duration, loop: true), out var error);
        Assert.Null(def);
        Assert.Contains("duration", error);
        Assert.Contains("範囲", error);
    }

    [Theory]
    [InlineData("1e38")]
    [InlineData("7200")]
    public void TooLongDuration_IsRejected(string duration)
    {
        var def = AnimationJson.Parse(Json(duration), out var error);
        Assert.Null(def);
        Assert.Contains("範囲", error);
    }

    [Theory]
    [InlineData("0.01")]
    [InlineData("0.25")]
    [InlineData("4")]
    [InlineData("3600")]
    public void DurationWithinRange_IsAccepted(string duration)
    {
        var def = AnimationJson.Parse(Json(duration), out var error);
        Assert.NotNull(def);
        Assert.Equal("", error);
    }
}
