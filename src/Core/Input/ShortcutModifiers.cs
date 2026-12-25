namespace SandBox.Core;

/// <summary>
/// ショートカットの主修飾キーの判定。Godot 非依存。
/// Windows/Linux は Ctrl、macOS は Command（Godot では MetaPressed）で、どちらでも反応させる。
/// </summary>
public static class ShortcutModifiers
{
    /// <summary>Ctrl か Meta（Command）のどちらかが押されているとき true。</summary>
    public static bool IsPrimary(bool ctrl, bool meta) => ctrl || meta;
}
