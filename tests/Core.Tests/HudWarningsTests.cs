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

    [Fact]
    public void Startup_StaysVisibleWhileLoading_ThenCountsFifteenSecondsFromReady()
    {
        // #228: 起動の警告は読み込みが終わる（操作できる）まで消さず、そこから 15 秒数える
        var w = new HudWarnings();
        w.Add("MOD の読み込みの警告");
        var held = w.TakeScreen();
        Assert.Equal("MOD の読み込みの警告", held!.Value.Text);
        Assert.True(double.IsPositiveInfinity(held.Value.Seconds));

        w.Add("ワールド情報の警告");
        var heldMore = w.TakeScreen();
        Assert.Equal("MOD の読み込みの警告\nワールド情報の警告", heldMore!.Value.Text);
        Assert.True(double.IsPositiveInfinity(heldMore.Value.Seconds));

        var ready = w.FinishLoading();
        Assert.Equal("MOD の読み込みの警告\nワールド情報の警告", ready!.Value.Text);
        Assert.Equal(15.0, ready.Value.Seconds);
        Assert.Equal(15.0, HudWarnings.StartupShowSeconds);
    }

    [Fact]
    public void AfterReady_NewWarningsUseRuntimeSeconds_AndOnlyTheNewText()
    {
        var w = new HudWarnings();
        w.Add("起動の警告");
        w.TakeScreen();
        w.FinishLoading();
        w.Add("後の警告");
        var m = w.TakeScreen();
        Assert.Equal("後の警告", m!.Value.Text);
        Assert.Equal(8.0, m.Value.Seconds);
        Assert.Equal(8.0, HudWarnings.RuntimeShowSeconds);
    }

    [Fact]
    public void FinishLoading_WithoutWarnings_ReturnsNull_AndOnlyOnce()
    {
        var w = new HudWarnings();
        Assert.Null(w.FinishLoading());
        Assert.False(w.Loading);
        w.Add("x");
        Assert.Null(w.FinishLoading());
    }

    [Fact]
    public void StartupHeldText_WithMoreThanThree_ShowsCountOfRest()
    {
        var w = new HudWarnings();
        foreach (var t in new[] { "a", "b", "c", "d" }) w.Add(t);
        w.TakeScreen();
        Assert.Equal("a\nb\nc\nほか 1 件の警告（ログを見る）", w.FinishLoading()!.Value.Text);
    }
}
