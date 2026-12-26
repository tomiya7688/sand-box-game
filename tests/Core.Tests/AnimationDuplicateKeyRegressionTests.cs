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
}
