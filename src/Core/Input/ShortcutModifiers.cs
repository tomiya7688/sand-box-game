namespace SandBox.Core;

/// <summary>
/// ショートカットの修飾キーの判定。Godot 非依存。
/// Windows/Linux は Ctrl、macOS は Command（Godot では MetaPressed）で、どちらでも反応させる。
/// </summary>
public static class ShortcutModifiers
{
    /// <summary>Ctrl か Meta（Command）のどちらかが押されているとき true。</summary>
    public static bool IsPrimary(bool ctrl, bool meta) => ctrl || meta;

    /// <summary>
    /// 主修飾キーだけが押されているとき true（Shift・Alt は無いこと）。
    /// Windows/Linux は Ctrl のみ（Win キー＝Meta は除外）。macOS は Command のみ（Ctrl は反応しない。#238）。
    /// </summary>
    public static bool IsPrimaryAlone(bool ctrl, bool meta, bool shift, bool alt, bool isMac)
    {
        if (shift || alt) return false;
        return isMac ? meta && !ctrl : ctrl && !meta;
    }

    /// <summary>修飾キーが 1 つも押されていないとき true（素のキーだけのショートカット用）。</summary>
    public static bool IsNoModifier(bool ctrl, bool meta, bool shift, bool alt) => !ctrl && !meta && !shift && !alt;
}
