namespace SandBox.Core;

/// <summary>
/// 動きを持つブロックの位置だけを保持する集合。
/// エンジンはこの集合だけを走査し、ワールド全体を走査しない。
/// </summary>
public sealed class ActiveBehaviorSet
{
    private readonly HashSet<WorldPos> _positions = new();
    // 次のティックで調べる位置。周りが変わるまで何も起きない位置は、エンジンが眠らせて外す（数万個の土や砂を毎ティック調べないため）
    private readonly HashSet<WorldPos> _awake = new();
    // 直近の BeginTick より後に起こした位置。ティックの途中で周りが変わった位置は眠らせない
    private readonly HashSet<WorldPos> _disturbed = new();

    /// <summary>登録済みの位置。</summary>
    public IReadOnlyCollection<WorldPos> Positions => _positions;

    /// <summary>次のティックで調べる位置の数。</summary>
    public int AwakeCount => _awake.Count;

    public bool Contains(WorldPos pos) => _positions.Contains(pos);

    /// <summary>位置を登録する。登録済みなら起こすだけ。</summary>
    public void Add(WorldPos pos)
    {
        _positions.Add(pos);
        _awake.Add(pos);
        _disturbed.Add(pos);
    }

    /// <summary>位置を外す。未登録なら何もしない。</summary>
    public void Remove(WorldPos pos)
    {
        _positions.Remove(pos);
        _awake.Remove(pos);
    }

    /// <summary>登録済みの位置を起こす。未登録なら何もしない。</summary>
    internal void Wake(WorldPos pos)
    {
        if (!_positions.Contains(pos)) return;
        _awake.Add(pos);
        _disturbed.Add(pos);
    }

    /// <summary>調べる位置の写しを返し、途中の変化の記録を始め直す。</summary>
    internal WorldPos[] BeginTick()
    {
        _disturbed.Clear();
        return _awake.ToArray();
    }

    /// <summary>このティックで起こされていなければ、眠らせる。</summary>
    internal void Sleep(WorldPos pos)
    {
        if (!_disturbed.Contains(pos)) _awake.Remove(pos);
    }
}
