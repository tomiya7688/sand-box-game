namespace SandBox.Core;

/// <summary>
/// 動きを持つブロックの位置だけを保持する集合。
/// エンジンはこの集合だけを走査し、ワールド全体を走査しない。
/// </summary>
public sealed class ActiveBehaviorSet
{
    private readonly HashSet<WorldPos> _positions = new();

    /// <summary>登録済みの位置。</summary>
    public IReadOnlyCollection<WorldPos> Positions => _positions;

    public bool Contains(WorldPos pos) => _positions.Contains(pos);

    /// <summary>位置を登録する。登録済みなら何もしない。</summary>
    public void Add(WorldPos pos) => _positions.Add(pos);

    /// <summary>位置を外す。未登録なら何もしない。</summary>
    public void Remove(WorldPos pos) => _positions.Remove(pos);
}
