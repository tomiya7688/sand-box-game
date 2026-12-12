namespace SandBox.Core;

/// <summary>セルをレジストリに照らして正規化する。</summary>
public static class StructureNormalizer
{
    /// <summary>
    /// HasFacing でない形の Facing を捨て（warning を返す）、HasFacing の形で Facing が null なら North にする。
    /// ブロック名がレジストリに無いときは null を返し、warning に理由を入れる。
    /// </summary>
    public static StructureCell? NormalizeCell(StructureCell cell, BlockRegistry registry, out string? warning)
    {
        warning = null;

        if (!registry.TryIdOf(cell.Block, out var id))
        {
            warning = $"未登録のブロックです: {cell.Block}";
            return null;
        }

        var hasFacing = registry.Get(id).Shape?.HasFacing == true;
        if (hasFacing)
            return cell.Facing is null ? cell with { Facing = SandBox.Core.Facing.North } : cell;

        if (cell.Facing is not null)
        {
            warning = $"向きを持たないブロックの向きを捨てました: {cell.Block}";
            return cell with { Facing = null };
        }
        return cell;
    }
}
