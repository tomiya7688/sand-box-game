using SandBox.Core;
using Xunit;

namespace Core.Tests;

public class HudWarningsTests
{
    [Fact]
    public void SameTextTwice_ShowsOnce()
    {
        // 保存失敗の同じ文が 30 秒ごとに続いても、画面には初回だけ出す（#228）
        var w = new HudWarnings();
        w.Add("保存に失敗した");
        Assert.Equal("保存に失敗した", w.TakeMessage());
        w.Add("保存に失敗した");
        Assert.Null(w.TakeMessage());
    }

    [Fact]
    public void NothingPending_TakesNull()
    {
        Assert.Null(new HudWarnings().TakeMessage());
    }

    [Fact]
    public void MoreThanThree_ShowsFirstThreeAndCountOfTheRest()
    {
        // 起動時の読み込み警告は先頭 3 件と残りの件数（#83、#228）
        var w = new HudWarnings();
        foreach (var t in new[] { "a", "b", "c", "d", "e" }) w.Add(t);
        Assert.Equal("a\nb\nc\nほか 2 件の警告（ログを見る）", w.TakeMessage());
        Assert.Null(w.TakeMessage());
    }

    [Fact]
    public void WarningsAddedBeforeFlush_AreKeptUntilTaken()
    {
        // HUD を作る前に出た警告（MOD の読み込みなど）は、作った後に一度に出せる（#83）
        var w = new HudWarnings();
        w.Add("MOD の読み込みの警告");
        w.Add("ワールド情報の警告");
        Assert.Equal("MOD の読み込みの警告\nワールド情報の警告", w.TakeMessage());
    }

    [Fact]
    public void TakenTextIsNotShownAgain_EvenIfAddedLater()
    {
        var w = new HudWarnings();
        w.Add("x");
        w.TakeMessage();
        w.Add("y");
        w.Add("x");
        Assert.Equal("y", w.TakeMessage());
    }

    [Fact]
    public void SameTextAfterItWasNotRepeatedInLaterRound_ShowsAgain()
    {
        // #228: 保存の失敗が止まった（次の保存ラウンドで出なかった）あとに同じ失敗が起きたら、もう一度出す
        var w = new HudWarnings();
        w.BeginRound();
        w.Add("保存に失敗した");
        Assert.Equal("保存に失敗した", w.TakeMessage());
        w.EndRound();
        w.BeginRound();
        w.EndRound(); // 成功した（同じ文は出なかった）ラウンド
        w.BeginRound();
        w.Add("保存に失敗した");
        Assert.Equal("保存に失敗した", w.TakeMessage());
    }

    [Fact]
    public void SameTextInConsecutiveFailingRounds_StaysSuppressed()
    {
        // 失敗が続く間は、同じ文を 30 秒ごとに出さない（#228）
        var w = new HudWarnings();
        w.BeginRound();
        w.Add("保存に失敗した");
        Assert.Equal("保存に失敗した", w.TakeMessage());
        w.EndRound();
        w.BeginRound();
        w.Add("保存に失敗した");
        w.EndRound();
        Assert.Null(w.TakeMessage());
        w.BeginRound();
        w.Add("保存に失敗した");
        w.EndRound();
        Assert.Null(w.TakeMessage());
    }
}
