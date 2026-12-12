namespace SandBox.Core;

/// <summary>構造物テンプレートモードの状態（モード、選択位置、回転、範囲の角）。Godot 非依存。</summary>
public sealed class StructureSelection
{
    public bool Active { get; private set; }
    public int Index { get; private set; }
    public int QuarterTurns { get; private set; }
    public WorldPos? CornerA { get; private set; }

    public StructureSelection() { Index = -1; }

    /// <summary>モードを切り替える。保留中の角 A は捨てる。</summary>
    public void ToggleMode()
    {
        Active = !Active;
        CornerA = null;
    }

    /// <summary>次のテンプレートへ。件数が 0 なら Index = -1。</summary>
    public void Cycle(int entryCount) => Index = entryCount <= 0 ? -1 : (Index + 1) % entryCount;

    /// <summary>90 度回す。0 → 1 → 2 → 3 → 0。</summary>
    public void Rotate() => QuarterTurns = (QuarterTurns + 1) % 4;

    /// <summary>1 回目は角 A を覚えて null。2 回目は (A, B) を返して A を捨てる。</summary>
    public (WorldPos A, WorldPos B)? PushCorner(WorldPos p)
    {
        if (CornerA is not { } a)
        {
            CornerA = p;
            return null;
        }
        CornerA = null;
        return (a, p);
    }

    /// <summary>
    /// 一覧が並べ替わった後も、選んでいたテンプレートを Id で選び直す。
    /// Id が一覧に無い（または null）なら、元の Index を一覧の範囲に収める（空なら -1）。
    /// </summary>
    public void KeepSelectionById(string? previousId, IReadOnlyList<StructureEntry> entries)
    {
        if (previousId is not null)
        {
            for (var i = 0; i < entries.Count; i++)
            {
                if (entries[i].Id != previousId) continue;
                Index = i;
                return;
            }
        }
        if (entries.Count == 0) Index = -1;
        else if (Index >= entries.Count) Index = entries.Count - 1;
    }

    /// <summary>Index が範囲外なら null。</summary>
    public StructureEntry? Selected(IReadOnlyList<StructureEntry> entries) =>
        Index >= 0 && Index < entries.Count ? entries[Index] : null;

    /// <summary>HUD の 1 行。</summary>
    public string Describe(IReadOnlyList<StructureEntry> entries) =>
        Selected(entries) is { } e ? $"構造物: {e.Id}（{QuarterTurns * 90}度）" : "構造物: なし";
}
