using SandBox.Core;
using Xunit;

namespace Core.Tests;

/// <summary>
/// ショートカットの主修飾キー判定。Windows/Linux は Ctrl、macOS は Command（Godot では MetaPressed）。
/// </summary>
public class ShortcutModifiersTests
{
    [Theory]
    [InlineData(false, false, false)]
    [InlineData(true, false, true)]
    [InlineData(false, true, true)]
    [InlineData(true, true, true)]
    public void IsPrimary_is_true_when_ctrl_or_meta(bool ctrl, bool meta, bool expected)
    {
        Assert.Equal(expected, ShortcutModifiers.IsPrimary(ctrl, meta));
    }
}
