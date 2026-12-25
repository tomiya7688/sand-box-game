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

    [Theory]
    [InlineData("src/Godot/PlayerController.cs")]
    [InlineData("src/Godot/Art/ArtSavePanel.cs")]
    [InlineData("src/Godot/Art/ArtEditorScreen.cs")]
    public void Shortcut_call_sites_use_IsPrimary_not_a_raw_Ctrl_check(string relativePath)
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir != null && !File.Exists(Path.Combine(dir.FullName, "src", "Godot", "Main.cs"))) dir = dir.Parent;
        Assert.NotNull(dir);

        var lines = File.ReadAllLines(Path.Combine(dir!.FullName, relativePath));
        var ctrlLines = lines.Select((text, index) => (text, number: index + 1))
            .Where(l => l.text.Contains("CtrlPressed"))
            .ToList();

        Assert.NotEmpty(ctrlLines);
        foreach (var (text, number) in ctrlLines)
        {
            Assert.True(text.Contains("ShortcutModifiers.IsPrimary("),
                $"{relativePath}:{number} は CtrlPressed を直接判定している（IsPrimary を使うこと）: {text.Trim()}");
        }
    }
}
