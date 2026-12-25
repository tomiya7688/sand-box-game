namespace SandBox.Core;

/// <summary>
/// 設置するブロックを枠（index 0 始まり）で選ぶ対応。Godot 非依存。
/// 枠の数は設置候補の数に従う（Issue #170: 9 件で打ち切らない）。数字キーで届く枠は Godot 側が決める。
/// 仕様判断: 範囲外の枠（負の値、または設置候補の数を超える）は無視し、何も選ばない。
/// </summary>
public static class PlaceableSlots
{
    /// <summary>空気のブロック id（World.SetBlock(pos, 0) と同じ）。</summary>
    public const ushort AirId = 0;

    /// <summary>枠 index に対応する設置ブロックの id。範囲外なら null。</summary>
    public static ushort? AtSlot(IReadOnlyList<ushort> placeable, int index)
    {
        if (index < 0 || index >= placeable.Count) return null;
        return placeable[index];
    }

    /// <summary>
    /// 中クリック（Pick Block）で、id と同じブロックの枠 index を返す。
    /// 空気、または枠に無い id は null。枠の内容は変えない。
    /// </summary>
    public static int? IndexOf(IReadOnlyList<ushort> placeable, ushort id)
    {
        if (id == AirId) return null;
        for (int i = 0; i < placeable.Count; i++)
            if (placeable[i] == id) return i;
        return null;
    }
}
