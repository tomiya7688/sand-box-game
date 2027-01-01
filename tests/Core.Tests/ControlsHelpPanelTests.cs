using System.Linq;
using SandBox.Core;
using Xunit;

namespace Core.Tests;

public class ControlsHelpPanelTests
{
    [Fact]
    public void Default_ShowsOnlyTheOneLineHint()
    {
        // 既定は F1 の 1 行だけ（画面を覆わない）
        var panel = new ControlsHelpPanel();
        Assert.False(panel.Expanded);
        Assert.Equal(new[] { "F1: 操作を表示" }, panel.Lines);
    }

    [Fact]
    public void Toggle_ShowsEveryEntry_AndToggleAgainHidesThem()
    {
        var panel = new ControlsHelpPanel();
        Assert.True(panel.Toggle());
        Assert.Equal(ControlsHelp.Lines(), panel.Lines);
        Assert.False(panel.Toggle());
        Assert.Single(panel.Lines);
    }

    [Fact]
    public void Entries_ListTheF1KeyAsTheToggle()
    {
        // 文書（一覧）にも F1 の働きを出す。F1 は他の操作と重ならない
        var f1 = ControlsHelp.Entries.Single(e => e.Keys == "F1");
        Assert.Contains("操作", f1.Action);
        Assert.Equal(1, ControlsHelp.Entries.Count(e => e.Keys == "F1"));
    }
}
