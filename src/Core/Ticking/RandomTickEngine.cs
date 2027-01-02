namespace SandBox.Core;

/// <summary>
/// ランダムティック。読み込み中のチャンクを 16x16x16 の区画に分け、区画ごとに無作為なマスを選んで、
/// そのブロックの random_tick の規則を 1 つ行う（#475, #350）。
/// 1 tick の費用には上限があり、超える分は次の tick に続きから回る（読み込み範囲が広いほど 1 マスあたりは遅くなる）。
/// </summary>
public sealed class RandomTickEngine
{
    private const int Sections = Chunk.Height / Chunk.SizeXZ;
    private static readonly (int X, int Y, int Z)[] Faces = { (1, 0, 0), (-1, 0, 0), (0, 1, 0), (0, -1, 0), (0, 0, 1), (0, 0, -1) };

    private sealed record Rule(bool? Covered, HashSet<ushort>? From, HashSet<ushort>? Through, int Distance, ushort Result, SpreadRule? Spread, ushort Target);

    private readonly World _world;
    private readonly Random _random;
    private readonly Dictionary<ushort, Rule[]> _rules = new();
    // 巡回の途中の位置（チャンクの一覧と、次に処理する区画の通し番号）
    private ChunkPos[] _order = Array.Empty<ChunkPos>();
    private int _next;
    private int _changes;

    /// <summary>random は乱数の差し替え口。規則の中の未登録のブロックは読み込み時に警告し、ここでは使わない。</summary>
    public RandomTickEngine(World world, BlockRegistry registry, Random random)
    {
        _world = world;
        _random = random;
        for (int id = 0; id < registry.Count; id++)
        {
            var self = (ushort)id;
            if (registry.Get(self).RandomTick is not { } source) continue;
            var rules = source.Select(r => Compile(registry, self, r)).OfType<Rule>().ToArray();
            if (rules.Length > 0) _rules[self] = rules;
        }
    }

    /// <summary>1 tick に 1 区画あたり選ぶマスの数。0 なら何もしない。</summary>
    public int SamplesPerSection { get; set; } = 3;

    /// <summary>1 tick に選ぶマスの数の上限。</summary>
    public int MaxSamplesPerTick { get; set; } = 12288;

    /// <summary>1 tick に書き換えるブロックの数の上限（メッシュの作り直しを抑える）。</summary>
    public int MaxChangesPerTick { get; set; } = 16;

    /// <summary>直近の Tick で選んだマスの数。</summary>
    public int LastSampleCount { get; private set; }

    public void Tick()
    {
        LastSampleCount = 0;
        _changes = 0;
        int samples = Math.Min(SamplesPerSection, MaxSamplesPerTick);
        if (_rules.Count == 0 || samples <= 0) return;

        // 同じ区画を 1 tick に 2 回処理しない
        int units = Math.Min(MaxSamplesPerTick / samples, _world.LoadedChunks.Count() * Sections);
        for (int u = 0; u < units && _changes < MaxChangesPerTick; u++)
        {
            if (_next >= _order.Length * Sections)
            {
                _order = _world.LoadedChunks.Select(c => c.Pos).ToArray();
                _next = 0;
            }
            int section = _next % Sections;
            var chunk = _world.GetChunk(_order[_next / Sections]);
            _next++;
            if (chunk is null || chunk.ReadOnly) continue;
            var origin = chunk.Pos.ToWorldOrigin();
            for (int i = 0; i < samples && _changes < MaxChangesPerTick; i++)
            {
                int n = _random.Next(Chunk.SizeXZ * Chunk.SizeXZ * Chunk.SizeXZ);
                int x = n & 15, z = (n >> 4) & 15, y = section * Chunk.SizeXZ + (n >> 8);
                LastSampleCount++;
                var id = chunk.Get(x, y, z);
                if (_rules.TryGetValue(id, out var rules)) Run(new WorldPos(origin.X + x, y, origin.Z + z), id, rules);
            }
        }
    }

    /// <summary>p のブロックの規則を 1 回行う。何か書き換えたら true。</summary>
    public bool TickBlock(WorldPos p)
    {
        var id = _world.GetBlock(p);
        if (!_rules.TryGetValue(id, out var rules)) return false;
        _changes = 0;
        Run(p, id, rules);
        return _changes > 0;
    }

    private static Rule? Compile(BlockRegistry registry, ushort self, RandomTickRule r)
    {
        HashSet<ushort>? Ids(IEnumerable<string> names) =>
            names.Where(n => registry.TryIdOf(n, out _)).Select(registry.IdOf).ToHashSet();

        HashSet<ushort>? from = null, through = null;
        if (r.Disconnected is { } d)
        {
            from = Ids(d.From)!;
            // 支えが 1 つも無いと全部が「支えを失った」になるので、規則ごと使わない
            if (from.Count == 0) return null;
            through = d.Through is null ? new HashSet<ushort> { self } : Ids(d.Through);
        }
        ushort result = 0, target = 0;
        if (r.Replace is not null && !registry.TryIdOf(r.Replace, out result)) return null;
        if (r.Spread is not null && !registry.TryIdOf(r.Spread.Block, out target)) return null;
        return new Rule(r.Covered, from, through, r.Disconnected?.Distance ?? 0, result, r.Spread, target);
    }

    /// <summary>条件が成り立つ最初の規則を行う。</summary>
    private void Run(WorldPos p, ushort id, Rule[] rules)
    {
        foreach (var rule in rules)
        {
            if (rule.Covered is { } covered && IsCovered(p) != covered) continue;
            if (rule.From is not null && !IsDisconnected(p, rule)) continue;
            if (rule.Spread is { } spread) Spread(p, id, spread, rule.Target);
            else Write(p, rule.Result);
            return;
        }
    }

    private void Write(WorldPos p, ushort id)
    {
        _world.SetBlock(p, id);
        // 壊せないブロックや底の保護で拒否された書き込みは数えない
        if (_world.GetBlock(p) == id) _changes++;
    }

    private void Spread(WorldPos p, ushort id, SpreadRule spread, ushort target)
    {
        for (int i = 0; i < spread.Attempts && _changes < MaxChangesPerTick; i++)
        {
            int dx = _random.Next(spread.Horizontal * 2 + 1) - spread.Horizontal;
            int dy = _random.Next(spread.Up + spread.Down + 1) - spread.Down;
            int dz = _random.Next(spread.Horizontal * 2 + 1) - spread.Horizontal;
            var to = new WorldPos(p.X + dx, p.Y + dy, p.Z + dz);
            if (to.Y < 0 || to.Y >= Chunk.Height || _world.GetChunk(to.Chunk) is null) continue;
            if (_world.GetBlock(to) != target) continue;
            if (spread.TargetCovered is { } covered && IsCovered(to) != covered) continue;
            Write(to, id);
        }
    }

    /// <summary>真上が不透明なブロックか液体。</summary>
    private bool IsCovered(WorldPos p)
    {
        var above = _world.Registry.GetOrMissing(_world.GetBlock(new WorldPos(p.X, p.Y + 1, p.Z)));
        return above.IsOpaque || above.Liquid;
    }

    /// <summary>
    /// 支えまで幅優先でたどる。届かず、しかも調べた範囲が全部読み込まれているときだけ true
    /// （未読み込みのチャンクに支えがあるかもしれないので、分からないときは何もしない）。
    /// </summary>
    private bool IsDisconnected(WorldPos start, Rule rule)
    {
        var seen = new HashSet<WorldPos> { start };
        var queue = new Queue<(WorldPos Pos, int Steps)>();
        queue.Enqueue((start, 0));
        bool unknown = false;
        while (queue.Count > 0)
        {
            var (pos, steps) = queue.Dequeue();
            foreach (var (dx, dy, dz) in Faces)
            {
                var next = new WorldPos(pos.X + dx, pos.Y + dy, pos.Z + dz);
                if (next.Y < 0 || next.Y >= Chunk.Height || !seen.Add(next)) continue;
                if (_world.GetChunk(next.Chunk) is null) { unknown = true; continue; }
                var id = _world.GetBlock(next);
                if (rule.From!.Contains(id)) return false;
                if (steps + 1 < rule.Distance && rule.Through!.Contains(id)) queue.Enqueue((next, steps + 1));
            }
        }
        return !unknown;
    }
}
