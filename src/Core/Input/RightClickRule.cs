namespace SandBox.Core;

/// <summary>右クリックの行き先。</summary>
public enum RightClickAction
{
    /// <summary>ブロックを置く（構造物モードでは構造物を置く）。</summary>
    Place,
    /// <summary>視線の先のブロックを操作する（interact）。</summary>
    Interact,
}

/// <summary>
/// 右クリックが操作か設置かを決める規則。Godot 非依存。
/// 規則: 視線の先に操作できるブロック（interact を宣言したブロック）があれば操作する。
/// ただししゃがみ中（Shift。歩行中）は操作せず設置する（Minecraft と同じ。#482）。
/// それ以外（何も当たらない、または操作できないブロック）は設置する。構造物モードでも同じ。
/// </summary>
public static class RightClickRule
{
    /// <summary>対象があり、それが操作できるブロックで、しゃがんでいないときだけ操作する。それ以外は設置。</summary>
    public static RightClickAction Decide(bool hasTarget, bool acceptsInteract, bool sneaking = false) =>
        hasTarget && acceptsInteract && !sneaking ? RightClickAction.Interact : RightClickAction.Place;

    /// <summary>構造物の予告を出すか。右クリックが設置になるときだけ出す（操作になる対象の上では出さない）。</summary>
    public static bool ShowsStructurePreview(bool hasTarget, bool acceptsInteract, bool sneaking = false) =>
        Decide(hasTarget, acceptsInteract, sneaking) == RightClickAction.Place;
}
