using SandBox.Core;
using Xunit;

namespace Core.Tests;

// Issue #194（項目 1）: アニメーション JSON のトップレベルの重複キーは拒否する（ShapeJson と同じ扱い）。
// 以前は JsonKeys.TryFindDuplicate を呼ばず、エラーも警告も出ずに後の値が使われていた。
public class AnimationDuplicateKeyRegressionTests
{
    [Fact]
    public void DuplicateDurationKey_IsRejected()
    {
        var def = AnimationJson.Parse(
            "{\"id\":\"t:a\",\"duration\":1,\"duration\":2,\"keyframes\":[{\"time\":0},{\"time\":2}]}",
            out var error);

        Assert.Null(def);
        Assert.Contains("キーが重複しています", error);
        Assert.Contains("duration", error);
    }

    // Issue #194（項目 3）: duration の型の誤りと範囲の超過を、別のメッセージで区別する。
    [Theory]
    [InlineData("\"1\"", "数値である必要があります")]
    [InlineData("1e39", "範囲を超えています")]
    [InlineData("-1", "正の数である必要があります")]
    public void DurationErrors_ReportTypeRangeAndSign_Separately(string duration, string expected)
    {
        var def = AnimationJson.Parse(
            "{\"id\":\"t:a\",\"duration\":" + duration + ",\"keyframes\":[{\"time\":0},{\"time\":1}]}",
            out var error);

        Assert.Null(def);
        Assert.Contains(expected, error);
    }

    // Issue #194: 同じ時刻の keyframe は「昇順でない」ではなく「重複」と報告し、時刻を名前に含める。
    [Fact]
    public void KeyframesWithSameTime_ReportDuplicate_NotAscending()
    {
        var def = AnimationJson.Parse(
            "{\"id\":\"t:a\",\"duration\":1,\"keyframes\":[{\"time\":0},{\"time\":0.5},{\"time\":0.5},{\"time\":1}]}",
            out var error);

        Assert.Null(def);
        Assert.Contains("重複", error);
        Assert.Contains("0.5", error);
        Assert.DoesNotContain("昇順", error);
    }

    // 本当に順序が逆のときは、従来どおり「昇順」と報告する。
    [Fact]
    public void KeyframesOutOfOrder_StillReportAscending()
    {
        var def = AnimationJson.Parse(
            "{\"id\":\"t:a\",\"duration\":1,\"keyframes\":[{\"time\":0},{\"time\":0.8},{\"time\":0.4},{\"time\":1}]}",
            out var error);

        Assert.Null(def);
        Assert.Contains("昇順", error);
        Assert.DoesNotContain("重複", error);
    }
}
