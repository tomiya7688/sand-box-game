namespace SandBox.Core;

/// <summary>
/// アイテム 1 種類分の個数。上限 (stackLimit) は呼び出し側が決める（既定値は持たない）。
/// </summary>
public sealed class ItemCount
{
    private int _count;

    public ItemCount(ushort itemId, int stackLimit)
    {
        if (stackLimit <= 0) throw new ArgumentOutOfRangeException(nameof(stackLimit), stackLimit, "スタック上限は 1 以上でなければならない。");
        ItemId = itemId;
        StackLimit = stackLimit;
    }

    public ushort ItemId { get; }

    public int StackLimit { get; }

    public int Count => _count;

    /// <summary>
    /// amount を加える。上限を超えた分（入らなかった数）を返す。
    /// </summary>
    public int Add(int amount)
    {
        if (amount <= 0) throw new ArgumentOutOfRangeException(nameof(amount), amount, "個数は 1 以上でなければならない。");
        int room = StackLimit - _count;
        int added = Math.Min(room, amount);
        _count += added;
        return amount - added;
    }

    /// <summary>
    /// amount を取り除く。個数が足りないときは何もせず false を返す。
    /// </summary>
    public bool Take(int amount)
    {
        if (amount <= 0) throw new ArgumentOutOfRangeException(nameof(amount), amount, "個数は 1 以上でなければならない。");
        if (_count < amount) return false;
        _count -= amount;
        return true;
    }
}
