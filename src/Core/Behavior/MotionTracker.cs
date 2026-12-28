namespace SandBox.Core;

/// <summary>
/// ブロックが動いた1回分の記録。見た目を滑らせるためだけに使い、保存しない。
/// </summary>
public readonly record struct MotionRecord(WorldPos From, WorldPos To, ushort BlockId, long StartTick, int Ticks)
{
    /// <summary>
    /// ティック時計から求めた進み具合（0〜1）。BehaviorEngine.TickCount と同じ時計を使うので、
    /// currentTick が StartTick + Ticks に達した（記録が捨てられる）ときにちょうど 1 になる。
    /// fractionOfTick は現在のティックの経過割合（0〜1）で、ティックの間を滑らかにするための補間。
    /// </summary>
    public double Progress(long currentTick, double fractionOfTick)
        => Math.Clamp((currentTick - StartTick + fractionOfTick) / Ticks, 0.0, 1.0);

    /// <summary>
    /// 移動先のマスの中心から見た、見た目の位置のずれ。
    /// t = clamp(elapsedTicks / Ticks, 0, 1)。戻り値は (From - To) * (1 - t)。
    /// 負の経過時間は開始位置（t = 0）と同じ扱いになる。
    /// </summary>
    public Vec3 SlideOffset(double elapsedTicks)
    {
        double t = Math.Clamp(elapsedTicks / Ticks, 0.0, 1.0);
        double k = 1.0 - t;
        return new Vec3(
            (float)((From.X - To.X) * k),
            (float)((From.Y - To.Y) * k),
            (float)((From.Z - To.Z) * k));
    }

    /// <summary>
    /// 期限が切れた記録のスライド用ノードを解放してよいか（Issue #6）。
    /// From と To のチャンクの再構築が済むまでは解放しない。打ち切られた再構築が残っていると、穴や二重描画になるため。
    /// 読み込まれていないチャンクは待たない。
    /// </summary>
    public bool CanReleaseSlideNode(World world)
        => world.GetChunk(From.Chunk) is not { MeshDirty: true }
        && world.GetChunk(To.Chunk) is not { MeshDirty: true };
}

/// <summary>
/// 見た目の移動記録を保持する。保存はしない。Version は記録が追加・削除されたときだけ増える。
/// </summary>
public sealed class MotionTracker
{
    /// <summary>1記録の Ticks として許される最小値。</summary>
    public const int MinTicks = 1;

    /// <summary>1記録の Ticks として許される最大値。</summary>
    public const int MaxTicks = EffectLimits.MaxTicks; // 唯一の定義は EffectLimits（#9）

    private readonly List<MotionRecord> _records = new();

    /// <summary>現在の記録（追加された順）。</summary>
    public IReadOnlyList<MotionRecord> Records => _records.AsReadOnly();

    /// <summary>記録が増減するたびに 1 増える。</summary>
    public int Version { get; private set; }

    /// <summary>記録を追加する。Ticks が 1〜20 の範囲外なら ArgumentOutOfRangeException。</summary>
    public void Add(MotionRecord r)
    {
        if (r.Ticks < MinTicks || r.Ticks > MaxTicks)
            throw new ArgumentOutOfRangeException(nameof(r), r.Ticks,
                $"Ticks must be between {MinTicks} and {MaxTicks}.");

        _records.Add(r);
        Version++;
    }

    /// <summary>currentTick で終わった記録（currentTick &gt;= StartTick + Ticks）を捨て、捨てたものを返す。</summary>
    public IReadOnlyList<MotionRecord> Prune(long currentTick)
    {
        var expired = new List<MotionRecord>();
        foreach (var r in _records)
        {
            if (IsExpired(r, currentTick))
                expired.Add(r);
        }

        if (expired.Count == 0)
            return expired;

        _records.RemoveAll(r => IsExpired(r, currentTick));
        Version++;
        return expired;
    }

    // StartTick + Ticks は上限付近で折り返すため、差の比較で判定する（StartTick と currentTick は 0 以上）
    private static bool IsExpired(MotionRecord r, long currentTick)
        => currentTick - r.StartTick >= r.Ticks;

    /// <summary>From か To が chunk に含まれる記録を捨て、捨てた数を返す。</summary>
    public int RemoveChunk(ChunkPos chunk)
    {
        int removed = _records.RemoveAll(r => r.From.Chunk == chunk || r.To.Chunk == chunk);
        if (removed > 0)
            Version++;
        return removed;
    }

    /// <summary>移動先が to と一致する記録のうち、最後に追加されたものを返す。</summary>
    public bool TryFindTo(WorldPos to, out MotionRecord record)
    {
        for (int i = _records.Count - 1; i >= 0; i--)
        {
            if (_records[i].To == to)
            {
                record = _records[i];
                return true;
            }
        }

        record = default;
        return false;
    }
}
