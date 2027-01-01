namespace SandBox.Core;

/// <summary>
/// 入れ物（容器。行動定義の "container" を持つブロック）の中身。世界ごとに 1 つ持ち、位置（WorldPos）をキーにする。
/// 中身はアイテム名 → 個数。チャンク形式には入れず、world 単位の chests.json に保存する（#69 の決定）。
/// 容量は置いた容器の定義（container.capacity）で決まるが、この型は容量を検査しない（呼び出し側が TryDeposit に渡す）。
/// 中身のある容器は、別のブロックに変えたり壊したりできない（World.SetBlock が拒否する）。
/// </summary>
public sealed class ContainerStore
{
    private readonly Dictionary<WorldPos, Dictionary<string, int>> _contents = new();
    private static readonly IReadOnlyDictionary<string, int> NoItems = new Dictionary<string, int>();

    /// <summary>保存していない変更があれば true。SaveFile で書いた後に MarkSaved で戻す。</summary>
    public bool IsDirty { get; private set; }

    /// <summary>中身のある容器の数。</summary>
    public int NonEmptyCount => _contents.Count;

    /// <summary>その位置の中身（アイテム名 → 個数）。空なら空の辞書。読み取り専用。</summary>
    public IReadOnlyDictionary<string, int> Contents(WorldPos p) =>
        _contents.TryGetValue(p, out var d) ? d : NoItems;

    /// <summary>その位置の中身の合計個数。</summary>
    public int Total(WorldPos p)
    {
        long sum = 0;
        if (_contents.TryGetValue(p, out var d)) foreach (var n in d.Values) sum += n;
        return (int)Math.Min(sum, int.MaxValue);
    }

    /// <summary>中身が無い（または記録が無い）とき true。</summary>
    public bool IsEmpty(WorldPos p) => !_contents.ContainsKey(p);

    /// <summary>
    /// item を count 個入れる。count は 1 以上。合計が capacity を超える、または 1 種類の個数が
    /// <see cref="EffectLimits.MaxItemCount"/> を超えるときは何も変えず false。
    /// </summary>
    public bool TryDeposit(WorldPos p, string item, int count, int capacity)
    {
        if (count < 1 || capacity < 1) return false;
        if ((long)Total(p) + count > capacity) return false;
        var have = _contents.TryGetValue(p, out var d) ? d.GetValueOrDefault(item) : 0;
        if ((long)have + count > EffectLimits.MaxItemCount) return false;
        d ??= _contents[p] = new Dictionary<string, int>();
        d[item] = have + count;
        IsDirty = true;
        return true;
    }

    /// <summary>
    /// item を count 個取り出す。足りなければ何も変えず false。count は 1 以上。
    /// 個数が 0 になった項目と、中身が空になった位置の記録は消す。
    /// </summary>
    public bool TryWithdraw(WorldPos p, string item, int count)
    {
        if (count < 1) return false;
        if (!_contents.TryGetValue(p, out var d) || d.GetValueOrDefault(item) < count) return false;
        d[item] -= count;
        if (d[item] == 0) d.Remove(item);
        if (d.Count == 0) _contents.Remove(p);
        IsDirty = true;
        return true;
    }

    /// <summary>その位置の中身を消す（容器が無くなった、または空の場所に別の物が置かれたとき）。</summary>
    public void Clear(WorldPos p)
    {
        if (_contents.Remove(p)) IsDirty = true;
    }

    /// <summary>
    /// 容器を from から to へ動かす（中身も一緒に動く）。to に古い中身があれば消す（to は空のマスへ移す前提）。
    /// from に中身が無ければ、to の古い中身だけを消す。
    /// </summary>
    public void Move(WorldPos from, WorldPos to)
    {
        if (from.Equals(to)) return;
        if (_contents.Remove(from, out var moved))
        {
            _contents[to] = moved;
            IsDirty = true;
        }
        else Clear(to);
    }

    /// <summary>その位置の中身を外して返す（無ければ null）。取り消しの巻き戻しで、ブロックを書き戻す間だけ預かる。</summary>
    internal Dictionary<string, int>? Detach(WorldPos p)
    {
        if (!_contents.Remove(p, out var d)) return null;
        IsDirty = true;
        return d;
    }

    /// <summary>Detach で預かった中身を p に戻す。</summary>
    internal void Attach(WorldPos p, Dictionary<string, int> items)
    {
        _contents[p] = items;
        IsDirty = true;
    }

    /// <summary>保存した後に呼ぶ。IsDirty を戻す。</summary>
    public void MarkSaved() => IsDirty = false;

    /// <summary>全位置の中身を、読み取り専用の列で返す（保存・テスト用）。</summary>
    public IEnumerable<(WorldPos Pos, IReadOnlyDictionary<string, int> Items)> All() =>
        _contents.OrderBy(kv => kv.Key.Y).ThenBy(kv => kv.Key.Z).ThenBy(kv => kv.Key.X)
            .Select(kv => (kv.Key, (IReadOnlyDictionary<string, int>)kv.Value));
}
