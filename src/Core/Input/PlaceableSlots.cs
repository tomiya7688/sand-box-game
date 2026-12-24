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

    /// <summary>空気のブロック id（World.SetBlock(pos, 0) と同じ）。</summary>
    public const ushort AirId = 0;

    /// <summary>枠 index（0〜8）に対応する設置ブロックの id。範囲外なら null。</summary>
    public static ushort? AtSlot(IReadOnlyList<ushort> placeable, int index)
    {
        if (index < 0 || index >= Count || index >= placeable.Count) return null;
        return placeable[index];
    }

    /// <summary>
    /// 中クリック（Pick Block）で、id と同じブロックの枠 index（0〜8）を返す。
    /// 空気、または枠（先頭 9 件）に無い id は null。枠の内容は変えない。
    /// </summary>
    public static int? IndexOf(IReadOnlyList<ushort> placeable, ushort id)
    {
        if (id == AirId) return null;
        int limit = Math.Min(Count, placeable.Count);
        for (int i = 0; i < limit; i++)
            if (placeable[i] == id) return i;
        return null;
    }
}
