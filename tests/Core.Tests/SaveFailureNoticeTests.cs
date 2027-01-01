using SandBox.Core;
using Xunit;

namespace Core.Tests;

// #228: 保存の失敗が続くとき、画面には初回だけ出す。成功の後の失敗は、もう一度出す。
public class SaveFailureNoticeTests
{
    [Fact]
    public void FirstFailure_IsShown()
    {
        var notice = new SaveFailureNotice();
        Assert.True(notice.ShouldShow("保存に失敗した"));
    }

    [Fact]
    public void RepeatedSameFailure_IsNotShownAgain()
    {
        var notice = new SaveFailureNotice();
        notice.ShouldShow("保存に失敗した");
        Assert.False(notice.ShouldShow("保存に失敗した"));
        Assert.False(notice.ShouldShow("保存に失敗した"));
    }

    [Fact]
    public void ChangedFailureText_IsShown()
    {
        var notice = new SaveFailureNotice();
        notice.ShouldShow("チャンク (0, 0) の保存に失敗");
        Assert.True(notice.ShouldShow("チャンク (1, 0) の保存に失敗"));
    }

    [Fact]
    public void SuccessThenSameFailure_IsShownAgain()
    {
        var notice = new SaveFailureNotice();
        notice.ShouldShow("保存に失敗した");
        Assert.False(notice.ShouldShow(null));
        Assert.True(notice.ShouldShow("保存に失敗した"));
    }

    [Fact]
    public void NoFailure_IsNeverShown()
    {
        var notice = new SaveFailureNotice();
        Assert.False(notice.ShouldShow(null));
    }
}
