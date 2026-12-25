using SandBox.Core;
using Xunit;

namespace Core.Tests;

// Issue #194: アニメーション JSON のトップレベルの重複キーは、他の読込と同じく警告して後の値を採用する（#132）。
// 現状は JsonKeys.TryFindDuplicate を呼んでいないため、警告が出ない（再現テスト）。
public class AnimationDuplicateKeyRegressionTests
{
    [Fact]
    public void DuplicateDurationKey_WarnsAndKeepsLastValue()
    {
        var notes = new List<string>();
        var def = AnimationJson.Parse(
            "{\"id\":\"t:a\",\"duration\":1,\"duration\":2,\"keyframes\":[{\"time\":0},{\"time\":2}]}",
            out var error, notes);

        Assert.NotNull(def);
        Assert.Equal("", error);
        Assert.Equal(2f, def!.Duration); // 後勝ちの値をそのまま採用する
        Assert.Contains(notes, n => n.Contains("キーが重複しています") && n.Contains("duration"));
    }
}
