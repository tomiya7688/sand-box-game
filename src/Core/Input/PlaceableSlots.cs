namespace SandBox.Core;

/// <summary>
/// 数字キー 1〜9 で設置するブロックを直接選ぶ枠の対応。Godot 非依存。
/// 枠 index は 0 始まり（キー 1 が index 0）。
/// 仕様判断: 範囲外の枠（9 を超える、または設置候補が枠の数に足りない）は無視し、何も選ばない。
/// </summary>
public static class PlaceableSlots
{
    /// <summary>数字キーの枠の数（1〜9）。</summary>
    public const int Count = 9;

    /// <summary>枠 index（0〜8）に対応する設置ブロックの id。範囲外なら null。</summary>
    public static ushort? AtSlot(IReadOnlyList<ushort> placeable, int index)
    {
        if (index < 0 || index >= Count || index >= placeable.Count) return null;
        return placeable[index];
    }
}
