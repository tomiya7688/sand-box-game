using System.Linq;
using SandBox.Core;
using Xunit;

namespace Core.Tests;

public class ControlsHelpTests
{
    [Fact]
    public void Lines_ListEveryEntryAsKeysAndAction()
    {
        var lines = ControlsHelp.Lines();
        Assert.Equal(ControlsHelp.Entries.Count, lines.Count);
        Assert.All(lines, line => Assert.Contains(": ", line));
    }

    [Fact]
    public void Entries_CoverTheUnexplainedControls()
    {
        // #286 で説明が無いと挙がった操作。どれも一覧に出る。
        var keys = ControlsHelp.Entries.Select(e => e.Keys).ToList();
        foreach (var key in new[] { "F2", "F4", "R", "3", "Tab", "2", "Esc", "Ctrl+Z", "Ctrl+Y" })
            Assert.Contains(key, keys);
    }

    [Fact]
    public void Esc_KeepsItsMouseCaptureMeaning()
    {
        // Esc の意味は #306 で決める。ここでは今の意味（マウスの取り込み切り替え）のままであることだけを見る。
        var esc = ControlsHelp.Entries.Single(e => e.Keys == "Esc");
        Assert.Contains("マウス", esc.Action);
    }

    [Fact]
    public void Entries_ExplainSneakAndRunningHotbar()
    {
        // #534: しゃがみ（歩行中の Shift）と、走行中の Ctrl+数字の持ち替えを一覧に出す
        var move = ControlsHelp.Entries.Single(e => e.Keys == "Space / Shift");
        Assert.Contains("しゃがみ", move.Action);
        var slots = ControlsHelp.Entries.Single(e => e.Keys == "1, 4〜9");
        Assert.Contains("走行中", slots.Action);
    }

    [Fact]
    public void Entries_HaveNoDuplicateKeys()
    {
        var keys = ControlsHelp.Entries.Select(e => e.Keys).ToList();
        Assert.Equal(keys.Count, keys.Distinct().Count());
    }

    [Fact]
    public void Entries_HaveNonEmptyKeysAndActions()
    {
        Assert.All(ControlsHelp.Entries, e =>
        {
            Assert.False(string.IsNullOrWhiteSpace(e.Keys));
            Assert.False(string.IsNullOrWhiteSpace(e.Action));
        });
    }
}
