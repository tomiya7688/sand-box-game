namespace SandBox.Core;

/// <summary>構造物テンプレートの Y 軸回転（上から見て時計回りに 90 度ずつ）。</summary>
public static class StructureRotator
{
    /// <summary>
    /// 上から見て時計回りに 90 度ずつ quarterTurns 回す（負や 4 以上は mod 4 に直す）。元は書き換えず、新しいテンプレートを返す。
    /// 90 度: (x,y,z) -> (sz-1-z, y, x)、大きさ (sz, sy, sx)。
    /// 180 度: (x,y,z) -> (sx-1-x, y, sz-1-z)。
    /// 270 度: (x,y,z) -> (z, y, sx-1-x)、大きさ (sz, sy, sx)。
    /// Facing が非 null のセルは 1 回につき +1（mod 4）。null は null のまま。
    /// </summary>
    public static StructureTemplate Rotate(StructureTemplate template, int quarterTurns)
    {
        var turns = ((quarterTurns % 4) + 4) % 4;
        var size = template.Size;
        var cells = template.Cells.ToList();

        for (var i = 0; i < turns; i++)
        {
            var before = size;
            cells = cells.Select(c => TurnOnce(c, before)).ToList();
            size = new StructureSize(before.Z, before.Y, before.X);
        }

        if (!StructureTemplate.TryCreate(template.Name, size, cells, template.Replaceable, out var rotated, out var error))
            throw new InvalidOperationException(error);
        return rotated!;
    }

    // 90 度を 1 回。sizeBefore は回す前の大きさ。
    private static StructureCell TurnOnce(StructureCell c, StructureSize sizeBefore) =>
        c with
        {
            X = sizeBefore.Z - 1 - c.Z,
            Z = c.X,
            Facing = AdvanceFacing(c.Facing),
        };

    private static Facing? AdvanceFacing(Facing? facing) =>
        facing is { } f ? (Facing)(((int)f + 1) % 4) : null;
}
