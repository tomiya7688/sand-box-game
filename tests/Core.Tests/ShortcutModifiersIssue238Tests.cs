using SandBox.Core;
using Xunit;

namespace Core.Tests;

// #238: macOS の主修飾キーは Command（meta）だけ。Ctrl だけでは反応しない（Godot の is_command_or_control_pressed と同じ）。
// Windows/Linux は Ctrl だけ。Win キー（Meta）単独では反応しない。
public class ShortcutModifiersIssue238Tests
{
    [Theory]
    // macOS: Command だけ → 反応する
    [InlineData(false, true, false, false, true, true)]
    // macOS: Ctrl だけ → 反応しない（Issue の規則）
    [InlineData(true, false, false, false, true, false)]
    // macOS: Command+Ctrl → 反応しない
    [InlineData(true, true, false, false, true, false)]
    // Windows/Linux: Ctrl だけ → 反応する
    [InlineData(true, false, false, false, false, true)]
    // Windows/Linux: Meta（Win）だけ → 反応しない
    [InlineData(false, true, false, false, false, false)]
    public void IsPrimaryAlone_follows_issue_238_rule(bool ctrl, bool meta, bool shift, bool alt, bool isMac, bool expected)
    {
        Assert.Equal(expected, ShortcutModifiers.IsPrimaryAlone(ctrl, meta, shift, alt, isMac));
    }
}
