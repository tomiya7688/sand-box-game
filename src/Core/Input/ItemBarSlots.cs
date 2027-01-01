namespace SandBox.Core;

/// <summary>
/// 画面下のアイテムバーの並びと選択枠。Godot 非依存。
/// 並びは アイテム一覧の登録順（places_block を持つもの）で、同じブロックは 1 枠にまとめる。空気は入れない。
/// 設置候補の全体は一覧に残す（ホイールと中クリックで全部選べる。#202、#170）。
/// バーに出すのは先頭 PlaceableSlots.Count 件まで。
/// </summary>
public static class ItemBarSlots
{
    /// <summary>アイテム一覧の places_block（登録順、無ければ null）から、重複と空気を除いた設置ブロック id の並びを返す。</summary>
    public static List<ushort> FromItems(IEnumerable<ushort?> placesBlockInOrder)
    {
        var result = new List<ushort>();
        foreach (var placed in placesBlockInOrder)
            if (placed is ushort id && id != PlaceableSlots.AirId && !result.Contains(id)) result.Add(id);
        return result;
    }

    /// <summary>バーに出す枠（先頭 PlaceableSlots.Count 件）。</summary>
    public static IReadOnlyList<ushort> Visible(IReadOnlyList<ushort> slots) =>
        slots.Take(PlaceableSlots.Count).ToList();

    /// <summary>
    /// 選択中のブロックの枠 index（0 始まり）。未選択、またはバーに無いブロック（10 件目以降）なら null。
    /// null のときバーは何も強調しない。選んでいる名前は選択の一言で出す。
    /// </summary>
    public static int? SelectedIndex(IReadOnlyList<ushort> slots, ushort? selectedId)
    {
        if (selectedId is not ushort id) return null;
        return PlaceableSlots.IndexOf(slots, id) is int index && index < PlaceableSlots.Count ? index : null;
    }
}
