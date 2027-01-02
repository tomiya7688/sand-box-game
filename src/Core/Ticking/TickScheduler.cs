namespace SandBox.Core;

/// <summary>固定間隔でティックを進める。描画フレームレートとは独立。</summary>
public sealed class TickScheduler
{
    /// <summary>1 回の Advance で進めるティック数の上限（追いつきスパイラル防止）。</summary>
    public const int MaxTicksPerAdvance = 10;

    private readonly World _world;
    private readonly BlockRegistry _registry;
    private readonly double _tickInterval;
    private readonly Dictionary<ushort, List<IBlockTicker>> _tickers = new();
    private readonly BehaviorEngine? _engine;
    private readonly RandomTickEngine? _randomTicks;
    private double _accumulator;
    private readonly List<(WorldPos Pos, ushort Id)> _due = new();

    public TickScheduler(World world, BlockRegistry registry, int ticksPerSecond = 20, long startTick = 0, BehaviorEngine? engine = null,
        RandomTickEngine? randomTicks = null)
    {
        if (ticksPerSecond <= 0) throw new ArgumentOutOfRangeException(nameof(ticksPerSecond));
        if (startTick < 0) throw new ArgumentOutOfRangeException(nameof(startTick)); // 負のティックは保存データに無い
        _world = world;
        _registry = registry;
        _engine = engine; // null なら動きは走らない
        _randomTicks = randomTicks;
        _tickInterval = 1.0 / ticksPerSecond;
        TickCount = startTick; // 保存済みのティック数から再開する
    }

    public long TickCount { get; private set; }

    /// <summary>直近のティックから次のティックまでの経過割合（0 以上 1 未満）。描画の補間に使う。</summary>
    public double Fraction => Math.Clamp(_accumulator / _tickInterval, 0.0, 1.0);

    /// <summary>指定ブロックIDにティック処理を登録する。</summary>
    public void RegisterTicker(ushort blockId, IBlockTicker ticker)
    {
        if (!_tickers.TryGetValue(blockId, out var list))
            _tickers[blockId] = list = new List<IBlockTicker>();
        // 同じ ticker（同じインスタンス）を同じ id に 2 回登録しても、1 ティックに 2 回走らない
        if (list.Exists(t => ReferenceEquals(t, ticker))) return;
        list.Add(ticker);
    }

    /// <summary>経過時間を蓄積し、溜まった分だけ（上限あり）ティックを進める。</summary>
    public void Advance(double deltaSeconds)
    {
        // 有限で正の経過時間だけ蓄積する。無限大や NaN を入れると蓄積値が壊れ、以後ティックが止まるため 0 扱いにする
        if (double.IsFinite(deltaSeconds) && deltaSeconds > 0) _accumulator += deltaSeconds;

        int steps = 0;
        while (_accumulator >= _tickInterval && steps < MaxTicksPerAdvance)
        {
            _accumulator -= _tickInterval;
            RunTick();
            steps++;
        }

        // 上限に達したら残りの遅れは捨てる（次回以降に追いつき続けない）
        if (steps == MaxTicksPerAdvance && _accumulator >= _tickInterval)
            _accumulator %= _tickInterval;
    }

    private void RunTick()
    {
        if (TickCount < long.MaxValue) TickCount++; // long の上限で折り返して負にしない（上限に留まる）
        _engine?.Tick(TickCount); // 動きの状態機械は 1 ティックに 1 回だけ進める
        _randomTicks?.Tick();
        if (_tickers.Count == 0) return;

        // 先に「このティック開始時点で ticker を持つブロック」を集める。
        // ティック中に動いた先のブロックは集めていないので、同じティックでもう一度 Tick されない（#153）。
        _due.Clear();
        foreach (var chunk in _world.LoadedChunks.ToArray())
        {
            var origin = chunk.Pos.ToWorldOrigin();
            for (int y = 0; y < Chunk.Height; y++)
            for (int z = 0; z < Chunk.SizeXZ; z++)
            for (int x = 0; x < Chunk.SizeXZ; x++)
            {
                var id = chunk.Get(x, y, z);
                if (_tickers.ContainsKey(id)) _due.Add((new WorldPos(origin.X + x, y, origin.Z + z), id));
            }
        }

        foreach (var (pos, id) in _due)
        {
            // ティック中に動いた・消えたブロックは、このティックでは処理しない
            if (_world.GetBlock(pos) != id) continue;
            if (!_tickers.TryGetValue(id, out var list)) continue;
            // ティック中に登録が増えても例外にしない。今回は開始時点の件数だけ回す（増えた分は次のティックから）
            int count = list.Count;
            for (int i = 0; i < count; i++) list[i].Tick(_world, pos, id);
        }
    }
}
