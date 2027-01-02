using System.Collections.Generic;

namespace SandBox.Core;

/// <summary>
/// 設置するブロックの初期値の決め方と、選んでいないときの案内。Godot 非依存。（#180）
/// 規則:
///  - 初期値（mod の設定名）が登録されていて空気でなければ、それを選ぶ。
///  - 初期値が未登録（または空気）なら、設置候補の先頭（空気でないもの）を選び、警告を出す。
///  - 候補も無ければ何も選ばず（空気は置かない）、警告を出す。
///  - 初期値の指定が無く候補の先頭が使えるときは、正常な設定なので警告は出さない。
/// 警告の文は呼び出し側が画面とログに出す。
/// </summary>
public static class InitialBlockChoice
{
    /// <summary>何も選んでいない状態で置く・壊すの操作をしたときに画面へ出す文。</summary>
    public const string NoSelectionNotice = "置くブロックが選ばれていない（数字キーか中クリックで選ぶ）";

    /// <summary>選んだ結果。Id が null なら何も選ばれていない。Warning は画面とログに出す文（無ければ null）。</summary>
    public readonly record struct Choice(ushort? Id, string? Warning);

    /// <param name="initialId">初期値の名前を解決した id。未登録なら null。</param>
    /// <param name="initialName">初期値の名前（警告の文に使う）。未指定なら null。</param>
    /// <param name="placeable">設置候補（アイテムバーの順）。</param>
    public static Choice Choose(ushort? initialId, string? initialName, IReadOnlyList<ushort> placeable)
    {
        if (initialId is { } id && id != PlaceableSlots.AirId) return new Choice(id, null);

        bool named = !string.IsNullOrEmpty(initialName);
        bool hasFallback = placeable.Count > 0 && placeable[0] != PlaceableSlots.AirId;
        if (hasFallback)
        {
            string? warning = named
                ? $"設置ブロックの初期値 {initialName} が未登録（または空気）のため、設置可能な先頭のブロックを選んだ"
                : null;
            return new Choice(placeable[0], warning);
        }

        return new Choice(null, $"設置ブロックの初期値 {initialName ?? "（未指定）"} が未登録で、設置可能なアイテムも無いため、ブロックを置けない");
    }
}
