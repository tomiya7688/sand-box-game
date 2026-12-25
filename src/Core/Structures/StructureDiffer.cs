namespace SandBox.Core;

/// <summary>2 つの構造物テンプレートの差分の 1 件。FromBlock == null は before に無い（空気）、ToBlock == null は after に無い（空気）。</summary>
public readonly record struct StructureDiffEntry(
    int X, int Y, int Z,
    string? FromBlock, Facing? FromFacing,
    string? ToBlock, Facing? ToFacing);

/// <summary>2 つの構造物テンプレートを比べる純粋関数。回転は呼び出し側で済ませておく。</summary>
public static class StructureDiffer
{
    /// <summary>
    /// 座標ごとに比べ、ブロック名または Facing が違う座標だけを返す。
    /// 片方に無いセルは空気として扱う。結果は (Y, Z, X) の昇順。
    /// </summary>
    public static IReadOnlyList<StructureDiffEntry> Diff(StructureTemplate before, StructureTemplate after)
    {
        ArgumentNullException.ThrowIfNull(before);
        ArgumentNullException.ThrowIfNull(after);

        var beforeCells = before.Cells.ToDictionary(c => (c.X, c.Y, c.Z));
        var afterCells = after.Cells.ToDictionary(c => (c.X, c.Y, c.Z));
        var keys = new HashSet<(int X, int Y, int Z)>(beforeCells.Keys);
        keys.UnionWith(afterCells.Keys);

        var result = new List<StructureDiffEntry>();
        foreach (var key in keys)
        {
            beforeCells.TryGetValue(key, out var a);
            afterCells.TryGetValue(key, out var b);

            string? fromBlock = beforeCells.ContainsKey(key) ? a.Block : null;
            string? toBlock = afterCells.ContainsKey(key) ? b.Block : null;
            Facing? fromFacing = beforeCells.ContainsKey(key) ? a.Facing : null;
            Facing? toFacing = afterCells.ContainsKey(key) ? b.Facing : null;

            if (fromBlock == toBlock && fromFacing == toFacing) continue;

            result.Add(new StructureDiffEntry(key.X, key.Y, key.Z, fromBlock, fromFacing, toBlock, toFacing));
        }

        result.Sort((p, q) =>
        {
            int c = p.Y.CompareTo(q.Y);
            if (c != 0) return c;
            c = p.Z.CompareTo(q.Z);
            return c != 0 ? c : p.X.CompareTo(q.X);
        });
        return result;
    }
}
