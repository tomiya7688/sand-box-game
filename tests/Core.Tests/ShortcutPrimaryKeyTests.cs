using SandBox.Core;
using Xunit;

namespace Core.Tests;

// #238: 主修飾キーは Ctrl（Windows/Linux）または Command（macOS、Godot では MetaPressed）。
// Ctrl だけ・Meta（Command）だけで主修飾ありと判定し、どちらも無しなら主修飾なし。
public class ShortcutPrimaryKeyTests
{
    [Fact]
    public void Meta_alone_counts_as_primary()
    {
        Assert.True(ShortcutModifiers.IsPrimary(ctrl: false, meta: true));
    }

    [Fact]
    public void Ctrl_alone_counts_as_primary()
    {
        Assert.True(ShortcutModifiers.IsPrimary(ctrl: true, meta: false));
    }

    [Fact]
    public void Neither_alone_is_not_primary()
    {
        Assert.False(ShortcutModifiers.IsPrimary(ctrl: false, meta: false));
    }
}
