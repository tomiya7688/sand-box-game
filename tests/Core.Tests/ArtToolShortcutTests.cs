using SandBox.Core.Art;
using Xunit;

namespace Core.Tests;

// #238: アートエディタのツール切り替え（B/E/G/I）。macOS の Command（Meta）でも、Ctrl でも、修飾なしでも同じツールを選ぶ。
public class ArtToolShortcutTests
{
    [Theory]
    [InlineData('B', ArtEditorTool.Brush)]
    [InlineData('E', ArtEditorTool.Eraser)]
    [InlineData('G', ArtEditorTool.Fill)]
    [InlineData('I', ArtEditorTool.Eyedropper)]
    public void Plain_letter_selects_tool(char key, ArtEditorTool expected)
    {
        Assert.Equal(expected, ArtToolShortcut.ToolFor(key, ctrl: false, meta: false));
    }

    [Theory]
    [InlineData('B', ArtEditorTool.Brush)]
    [InlineData('E', ArtEditorTool.Eraser)]
    [InlineData('G', ArtEditorTool.Fill)]
    [InlineData('I', ArtEditorTool.Eyedropper)]
    public void Command_letter_selects_same_tool_as_plain(char key, ArtEditorTool expected)
    {
        Assert.Equal(expected, ArtToolShortcut.ToolFor(key, ctrl: false, meta: true));
        Assert.Equal(ArtToolShortcut.ToolFor(key, ctrl: false, meta: false), ArtToolShortcut.ToolFor(key, ctrl: false, meta: true));
    }

    [Theory]
    [InlineData('B', ArtEditorTool.Brush)]
    [InlineData('E', ArtEditorTool.Eraser)]
    [InlineData('G', ArtEditorTool.Fill)]
    [InlineData('I', ArtEditorTool.Eyedropper)]
    public void Ctrl_letter_also_selects_tool(char key, ArtEditorTool expected)
    {
        Assert.Equal(expected, ArtToolShortcut.ToolFor(key, ctrl: true, meta: false));
    }

    [Theory]
    [InlineData('A')]
    [InlineData('Z')]
    [InlineData('S')]
    [InlineData('Y')]
    [InlineData('1')]
    public void Unrelated_key_selects_none(char key)
    {
        Assert.Null(ArtToolShortcut.ToolFor(key, ctrl: false, meta: false));
        Assert.Null(ArtToolShortcut.ToolFor(key, ctrl: false, meta: true));
        Assert.Null(ArtToolShortcut.ToolFor(key, ctrl: true, meta: false));
    }
}
