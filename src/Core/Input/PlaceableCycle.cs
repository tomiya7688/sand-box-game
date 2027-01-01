namespace SandBox.Core;

/// <summary>
/// ホイールで設置候補を順に選ぶ送り。Godot 非依存。
/// 数字キーの枠（先頭 9 件）に入らない候補も、この送りで全部選べる（#202）。
/// 規則:
///  - 前へ（delta &gt; 0）は次の候補、後ろへ（delta &lt; 0）は前の候補。端は反対側へ回り込む。
///  - 何も選んでいない、または今の候補が一覧に無いときは、前へなら先頭、後ろへなら末尾を選ぶ。
///  - 一覧が空なら null。delta が 0 なら今の候補を返す。
/// </summary>
public static class PlaceableCycle
{
    /// <summary>delta の向きに 1 つ送った設置候補の id を返す。</summary>
    /// <param name="placeable">設置候補の一覧（登録順）。</param>
    /// <param name="current">今選んでいる id。未選択なら null。</param>
    /// <param name="delta">正で前へ、負で後ろへ。0 なら今の候補を返す。</param>
    public static ushort? Step(IReadOnlyList<ushort> placeable, ushort? current, int delta)
    {
        if (placeable.Count == 0) return null;
        int index = current is ushort id ? IndexOf(placeable, id) : -1;
        if (delta == 0) return index >= 0 ? placeable[index] : null;
        if (index < 0) return delta > 0 ? placeable[0] : placeable[placeable.Count - 1];
        int next = ((index + (delta > 0 ? 1 : -1)) % placeable.Count + placeable.Count) % placeable.Count;
        return placeable[next];
    }

    private static int IndexOf(IReadOnlyList<ushort> placeable, ushort id)
    {
        for (int i = 0; i < placeable.Count; i++)
            if (placeable[i] == id) return i;
        return -1;
    }
}
