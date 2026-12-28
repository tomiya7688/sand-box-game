using SandBox.Core;
using Xunit;

namespace Core.Tests;

// #483: ショートカットは、対応する修飾キーの組み合わせだけに反応する。
// Win+Z・Ctrl+Shift+Z・Ctrl+2・Ctrl+Q などで誤反応しないことを固定する。
public class ShortcutModifiersExactTests
{
    // 元に戻す（Z）: Windows/Linux は Ctrl だけ、macOS は Command だけ（#238）。Shift・Alt が加わると反応しない。
    [Theory]
    // Windows/Linux
    [InlineData(true, false, false, false, false, true)]   // Ctrl+Z
    [InlineData(false, true, false, false, false, false)]  // Win+Z（Meta だけ）は元に戻さない
    [InlineData(true, true, false, false, false, false)]   // Ctrl+Win+Z
    [InlineData(true, false, true, false, false, false)]   // Ctrl+Shift+Z は元に戻さない
    [InlineData(true, false, false, true, false, false)]   // Ctrl+Alt+Z
    [InlineData(false, false, false, false, false, false)] // Z だけ
    // macOS
    [InlineData(false, true, false, false, true, true)]    // Command+Z
    [InlineData(true, false, false, false, true, false)]   // Ctrl+Z（macOS では反応しない。#238）
    [InlineData(true, true, false, false, true, false)]    // Ctrl+Command+Z
    [InlineData(false, true, true, false, true, false)]    // Command+Shift+Z は元に戻さない
    public void IsPrimaryAlone_accepts_only_the_exact_primary_modifier(bool ctrl, bool meta, bool shift, bool alt, bool isMac, bool expected)
    {
        Assert.Equal(expected, ShortcutModifiers.IsPrimaryAlone(ctrl, meta, shift, alt, isMac));
    }

    // 修飾キーなしのキー（数字 2、Q、Tab、R、3 など）は、修飾キーが 1 つでも押されていたら反応しない。
    [Theory]
    [InlineData(false, false, false, false, true)]  // 素の 2、Q
    [InlineData(true, false, false, false, false)]  // Ctrl+2、Ctrl+Q
    [InlineData(false, true, false, false, false)]  // Win+2、Command+Q
    [InlineData(false, false, true, false, false)]  // Shift+2
    [InlineData(false, false, false, true, false)]  // Alt+2
    public void IsNoModifier_is_true_only_when_no_modifier_is_held(bool ctrl, bool meta, bool shift, bool alt, bool expected)
    {
        Assert.Equal(expected, ShortcutModifiers.IsNoModifier(ctrl, meta, shift, alt));
    }
}
