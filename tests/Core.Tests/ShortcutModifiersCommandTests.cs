using SandBox.Core;
using Xunit;

namespace Core.Tests;

// #238: 主修飾キーは Ctrl（Windows/Linux）または Command（macOS、Godot では MetaPressed）。
// Ctrl だけ・Meta（Command）だけ・両方で主修飾あり、どちらも無しで主修飾なし、を固定する。
public class ShortcutModifiersCommandTests
{
    [Fact]
    public void Ctrl_alone_is_primary()
    {
        Assert.True(ShortcutModifiers.IsPrimary(ctrl: true, meta: false));
    }

    [Fact]
    public void Meta_alone_is_primary()
    {
        Assert.True(ShortcutModifiers.IsPrimary(ctrl: false, meta: true));
    }

    [Fact]
    public void Neither_is_not_primary()
    {
        Assert.False(ShortcutModifiers.IsPrimary(ctrl: false, meta: false));
    }

    [Fact]
    public void Both_is_primary()
    {
        Assert.True(ShortcutModifiers.IsPrimary(ctrl: true, meta: true));
    }
}
