using SandBox.Core;
using Xunit;

namespace Core.Tests;

// #238: macOS では Command が MetaPressed に立つ。Command だけ押したときもショートカットとして扱うことを固定する。
// 呼び出し側（Godot の入力処理）が CtrlPressed だけで判定せず、MetaPressed も渡していることを文の形で確かめる。
public class ShortcutModifiersMetaTests
{
    [Fact]
    public void IsPrimary_is_true_for_meta_only_command_key()
    {
        Assert.True(ShortcutModifiers.IsPrimary(ctrl: false, meta: true));
    }

    [Fact]
    public void IsPrimary_is_false_when_no_modifier_is_pressed()
    {
        Assert.False(ShortcutModifiers.IsPrimary(ctrl: false, meta: false));
    }

    [Theory]
    [InlineData("PlayerController.cs", "undoKey")]
    [InlineData("Art/ArtSavePanel.cs", "saveKey")]
    [InlineData("Art/ArtEditorScreen.cs", "key")]
    public void Godot_shortcut_callers_pass_both_ctrl_and_meta(string file, string variable)
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir != null && !File.Exists(Path.Combine(dir.FullName, "src", "Godot", "PlayerController.cs"))) dir = dir.Parent;
        Assert.NotNull(dir);
        var code = MainSaveGateWiringTests.Code(File.ReadAllText(Path.Combine(dir!.FullName, "src", "Godot", file)));

        var pattern = @"ShortcutModifiers\.IsPrimaryAlone\(\s*" + variable + @"\.CtrlPressed,\s*" + variable + @"\.MetaPressed,\s*" + variable + @"\.ShiftPressed,\s*" + variable + @"\.AltPressed,\s*OS\.GetName\(\)\s*==\s*""macOS""\s*\)";
        Assert.Matches(pattern, code);
    }
}
