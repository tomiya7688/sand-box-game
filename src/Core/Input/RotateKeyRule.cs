namespace SandBox.Core;

/// <summary>R を押したときにすること。</summary>
public enum RotateKeyAction
{
    /// <summary>何もしない（修飾キー付き）。</summary>
    None,
    /// <summary>構造物モード中: 選んでいる構造物を 90 度回す。</summary>
    Rotate,
    /// <summary>通常モード: 何も回さず、置く向きは置くときの視線で決まることを一言出す（#55）。</summary>
    ExplainNormalMode,
}

/// <summary>
/// R キーの決まり（#55）。Godot 非依存。
/// R は構造物の回転に使う。通常モードでは向きを回す操作は無く、向きは置くときの視線で決まるので、
/// 押したときに何も起きないままにせず、その旨を出す。通常モードの向きの表示は PlacementHintRule（#179）が出す。
/// </summary>
public static class RotateKeyRule
{
    /// <summary>通常モードで R を押したときの一言。</summary>
    public const string NormalModeNotice = "通常モードの向きは置くときの視線で決まる（R は構造物モードで回す）";

    public static RotateKeyAction Decide(bool structureActive, bool ctrl, bool meta, bool shift, bool alt)
    {
        if (!ShortcutModifiers.IsNoModifier(ctrl, meta, shift, alt)) return RotateKeyAction.None;
        return structureActive ? RotateKeyAction.Rotate : RotateKeyAction.ExplainNormalMode;
    }
}
