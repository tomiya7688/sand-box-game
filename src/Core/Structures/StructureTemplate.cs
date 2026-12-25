namespace SandBox.Core;

/// <summary>箱の中の 1 セル。座標は箱の最小の角が (0,0,0)。Facing は HasFacing の形のブロックだけ非 null。</summary>
public readonly record struct StructureCell(int X, int Y, int Z, string Block, Facing? Facing);

/// <summary>箱の大きさ。</summary>
public readonly record struct StructureSize(int X, int Y, int Z);

/// <summary>構造物テンプレート。生成は TryCreate だけで行い、検証済みの値だけを持つ。</summary>
public sealed class StructureTemplate
{
    private readonly StructureCell[] _cells;
    private readonly HashSet<string> _replaceable;

    private StructureTemplate(string? name, StructureSize size, StructureCell[] cells, HashSet<string> replaceable)
    {
        Name = name;
        Size = size;
        _cells = cells;
        _replaceable = replaceable;
    }

    public string? Name { get; }
    public StructureSize Size { get; }

    /// <summary>(Y, Z, X) の昇順に並ぶ。空気は含まない。1 件以上。</summary>
    public IReadOnlyList<StructureCell> Cells => _cells;

    /// <summary>置き換えてよいブロック名（既定は空）。</summary>
    public IReadOnlySet<string> Replaceable => _replaceable;

    /// <summary>検証に通ればテンプレートを作る。失敗時は error に日本語の 1 行を入れる。</summary>
    public static bool TryCreate(string? name, StructureSize size, IEnumerable<StructureCell> cells,
        IEnumerable<string>? replaceable, out StructureTemplate? template, out string error)
    {
        template = null;

        if (size.X < 1 || size.Y < 1 || size.Z < 1)
        {
            error = "箱の大きさは各要素が 1 以上である必要があります。";
            return false;
        }
        if (size.X > StructureLimits.MaxX || size.Y > StructureLimits.MaxY || size.Z > StructureLimits.MaxZ)
        {
            error = $"箱の大きさは {StructureLimits.MaxX}×{StructureLimits.MaxY}×{StructureLimits.MaxZ} 以下である必要があります。";
            return false;
        }

        var list = cells as IList<StructureCell> ?? cells.ToList();
        if (list.Count == 0)
        {
            error = "セルは 1 個以上必要です。";
            return false;
        }
        if (list.Count > StructureLimits.MaxCells)
        {
            error = $"セルは最大 {StructureLimits.MaxCells} 個です。";
            return false;
        }

        var seen = new HashSet<(int, int, int)>();
        foreach (var cell in list)
        {
            if (string.IsNullOrEmpty(cell.Block))
            {
                error = $"ブロック名が空のセルがあります（{cell.X},{cell.Y},{cell.Z}）。";
                return false;
            }
            if (cell.Block == "base:air")
            {
                error = $"空気はセルにできません（{cell.X},{cell.Y},{cell.Z}）。";
                return false;
            }
            if (cell.X < 0 || cell.X >= size.X || cell.Y < 0 || cell.Y >= size.Y || cell.Z < 0 || cell.Z >= size.Z)
            {
                error = $"セルが箱の外にあります（{cell.X},{cell.Y},{cell.Z}）。";
                return false;
            }
            if (cell.Facing is { } facing && (int)facing > (int)Facing.West)
            {
                error = $"向きが範囲外のセルがあります（{cell.X},{cell.Y},{cell.Z}）。";
                return false;
            }
            if (!seen.Add((cell.X, cell.Y, cell.Z)))
            {
                error = $"同じ座標のセルが重複しています（{cell.X},{cell.Y},{cell.Z}）。";
                return false;
            }
        }

        var sorted = list
            .OrderBy(c => c.Y)
            .ThenBy(c => c.Z)
            .ThenBy(c => c.X)
            .ToArray();
        var replace = replaceable == null ? new HashSet<string>() : new HashSet<string>(replaceable);

        template = new StructureTemplate(name, size, sorted, replace);
        error = "";
        return true;
    }
}
