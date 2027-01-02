namespace SandBox.Core;

/// <summary>再生するアニメーションの ID と、開始時刻（秒）。</summary>
public readonly record struct AnimationPlayback(string AnimationId, float StartSeconds);

/// <summary>隣のブロックの ID と、動きを持つならその状態名（それ以外は null）。</summary>
internal readonly record struct NeighborInfo(ushort BlockId, string? State);

/// <summary>
/// 動きを持つブロックの状態機械をティックごとに進める。
/// 走査するのは ActiveBehaviorSet に登録された位置だけ。
/// </summary>
public sealed class BehaviorEngine
{
    /// <summary>1 秒あたりのティック数（TickScheduler の既定と同じ）。</summary>
    public const int TicksPerSecond = 20;

    private readonly World _world;
    private readonly IReadOnlyDictionary<ushort, BehaviorDefinition> _behaviorByBlock;
    private readonly ActiveBehaviorSet _active;
    private readonly EffectPlanner _planner;
    // chance 条件の乱数の種。同じ種・同じ位置・同じティックなら必ず同じ結果になる
    private readonly long _seed;
    // 定義ごとの modSeed（定義 ID の固定ハッシュ）
    // 定義は record なので、辞書は参照で引く（既定の等値は全欄を比べ、位置ごとに何度も引くと遅い）
    private readonly Dictionary<BehaviorDefinition, ulong> _modSeeds = new(ReferenceEqualityComparer.Instance);
    // chance 条件ごとの塩（定義の中での通し番号）。同じ位置・同じティックでも条件ごとに別の値にする
    private readonly Dictionary<ChanceCondition, int> _chanceSalts = new(ReferenceEqualityComparer.Instance);
    // 実行中の Tick のワールドのティック数
    private long _worldTick;
    // 隣の情報は NeighborDir の値を添字にした配列（位置ごとに辞書を作らない）
    private static readonly int NeighborDirCount = Enum.GetValues<NeighborDir>().Length;
    private static readonly NeighborInfo?[] NoNeighbors = new NeighborInfo?[NeighborDirCount];

    // 定義ごとに、neighbor 条件が使う dir（重複なし）
    private readonly Dictionary<BehaviorDefinition, NeighborDir[]> _neighborDirs = new(ReferenceEqualityComparer.Instance);
    // 信号を出す状態を持つ定義があるか
    private bool _hasEmitters;

    // 右クリックした操作者。そのブロックの次の処理で使って捨てる。保存しない
    private readonly Dictionary<WorldPos, PlayerState> _actors = new();

    // 作用を計画できなかった理由。同じ文は 1 回だけ出す（信号が続くと毎ティック同じ失敗になるため）
    private readonly HashSet<string> _warned = new();
    private readonly List<string> _warnings = new();

    /// <summary>前に取り出した後に出た警告を返して空にする。画面とログに出すのは呼び出し側。</summary>
    public IReadOnlyList<string> DrainWarnings()
    {
        var result = _warnings.ToArray();
        _warnings.Clear();
        return result;
    }

    /// <summary>ブロックの見た目の移動記録。エンジンが所有し、保存しない。</summary>
    public MotionTracker Motions { get; } = new();

    /// <summary>
    /// エンジン自身のティック数。Tick の最初に 1 増える。保存しない。
    /// TickScheduler の TickCount とは別のカウンタ。
    /// </summary>
    public long TickCount { get; private set; }

    /// <summary>
    /// 条件 player_on の判定。引数はブロックの位置で、プレイヤーの体がその上に接していれば真を返す。
    /// 体の形は Core が持たないので、画面側（Godot）が渡す。null のときは常に偽。保存せず、Tick の前に設定する。
    /// </summary>
    public Func<WorldPos, bool>? StandingProbe { get; set; }

    /// <summary>items / recipes は効果 craft（レシピの材料と完成品）に使う。省くと craft は何も作れない。</summary>
    public BehaviorEngine(
        World world,
        IReadOnlyDictionary<ushort, BehaviorDefinition> behaviorByBlock,
        ActiveBehaviorSet active,
        long seed,
        ItemRegistry? items = null,
        RecipeRegistry? recipes = null)
    {
        _world = world ?? throw new ArgumentNullException(nameof(world));
        _behaviorByBlock = behaviorByBlock ?? throw new ArgumentNullException(nameof(behaviorByBlock));
        _active = active ?? throw new ArgumentNullException(nameof(active));
        _planner = new EffectPlanner(_world, items, recipes);
        _world.Watch(_active);
        _seed = seed;

        foreach (var def in _behaviorByBlock.Values) Register(def);
    }

    /// <summary>
    /// 定義ごとの索引（modSeed・neighbor の dir・chance の番号）を作る。
    /// コンストラクタの後に足された定義は、最初に引いたときにここを通る（Issue #328）。
    /// </summary>
    private void Register(BehaviorDefinition def)
    {
        // 定義は読み込み時に検証済みだが、直接組み立てた定義も受け付けるため、ここでも範囲を確かめる
        Validate(def);
        _modSeeds[def] = ModSeed(def.Id);
        var dirs = new HashSet<NeighborDir>();
        foreach (var st in def.States.Values)
            foreach (var t in st.Transitions) CollectDirs(t.When, dirs);

        // 状態名の順に数えるので、辞書の並びによらず同じ番号になる
        int salt = 0;
        foreach (var name in def.States.Keys.Order(StringComparer.Ordinal))
            foreach (var t in def.States[name].Transitions) AssignSalts(t.When, ref salt);

        _neighborDirs[def] = dirs.ToArray();
        _hasEmitters |= def.States.Values.Any(st => st.Signal is > 0);
    }

    /// <summary>
    /// このブロックの右クリックが操作（Interact）になるか。行動定義の "interact": true で決まる。動きが無いブロックは false。
    /// interact_items を書いた定義は、持ち物（heldItemId）がその一覧にあるときだけ操作になる。持ち物が無いなら null。
    /// </summary>
    public bool AcceptsInteract(ushort blockId, ushort? heldItemId = null)
    {
        if (!_behaviorByBlock.TryGetValue(blockId, out var def)) return false;
        // 容器は右クリックで出し入れするので、"interact" が無くても操作になる
        if (!def.Interact && def.ContainerCapacity is null) return false;
        if (def.InteractItemNames.Count == 0) return true;
        return heldItemId is ushort held && def.InteractItemIds.Contains(held);
    }

    /// <summary>
    /// プレイヤーの右クリックを記録する。次の Tick の player_interact で使われる。
    /// 動きを持たないブロックや未読み込みチャンクでは何もしない。
    /// actor は持ち物を使う遷移（has / take / give）の対象で、先に押した人が残る。
    /// actor が無いと、それらの遷移は飛ばされる。
    /// </summary>
    /// <summary>位置が動作の対象（有効集合）か。対象でなければ Interact は何もしない（#108）。呼び出し側が理由を出すために使う。</summary>
    public bool IsActiveAt(WorldPos pos) => _active.Contains(pos);

    public void Interact(WorldPos pos, PlayerState? actor = null)
    {
        // 有効集合にない位置は無視する（InteractPending をどこにも立てない）
        if (!_active.Contains(pos)) return;
        if (!TryResolve(pos, out var chunk, out var def)) return;
        // 読み取り専用チャンクは動かさないので、右クリックも受け付けない
        if (chunk.ReadOnly) return;
        var current = CurrentOrInitial(chunk, pos, def);
        if (current.InteractPending) return;
        if (actor is null) _actors.Remove(pos);
        else _actors[pos] = actor;
        chunk.SetBehaviorState(pos.LocalX, pos.Y, pos.LocalZ, current with { InteractPending = true });
    }

    /// <summary>ワールドのティックを持たない呼び出し用。エンジン自身の次のティック数をワールドのティックとして使う。</summary>
    public void Tick() => Tick(TickCount + 1);

    /// <summary>
    /// 1 ティック進める。worldTick は保存されるワールドのティック数で、chance 条件の判定に使う。
    /// まず全ブロックの受信信号を、このティック開始時の状態から求める（処理順に依存しないため）。
    /// その後、各ブロックについて TicksInState を進め、遷移を上から評価して最初の 1 つだけ採り、
    /// InteractPending を消す。状態が変わったブロックだけ書き戻す（チャンクの SaveDirty が立つ）。
    /// </summary>
    public void Tick(long worldTick)
    {
        _worldTick = worldTick;
        // (1) カウンタを進め、期限の切れた移動記録を捨てる。両端のチャンクは見た目が変わるので再メッシュ対象にする
        TickCount++;
        foreach (var r in Motions.Prune(TickCount))
        {
            _world.MarkCellMeshDirty(r.To);
            _world.MarkCellMeshDirty(r.From);
        }

        // 走査中に集合を変更するため、位置の写しを取り、処理順を固定する（Y、Z、X の昇順）
        // 眠っている位置（周りが変わるまで何も起きない）は調べない
        var positions = _active.BeginTick();
        Array.Sort(positions, WorldPosOrder.Instance);

        // 集合から外れた位置（チャンクの解放など）の操作者は捨てる
        foreach (var p in _actors.Keys.Where(p => !_active.Contains(p)).ToArray()) _actors.Remove(p);

        // このティックに作用が触れた位置（移動元・移動先・設置先）。残りのティックでは処理を飛ばす
        var touched = new HashSet<WorldPos>();

        // (1) 受信信号を先に全て求める。出力の変化は次のティックで隣に届く
        var received = new int[positions.Length];
        // 隣の情報も、ブロックの書き戻しが始まる前に全位置分を集める（neighbor を使う定義の位置だけ）
        var neighbors = new NeighborInfo?[]?[positions.Length];
        Func<WorldPos, int> emittedAt = EmittedAt;
        for (int i = 0; i < positions.Length; i++)
        {
            var pos = positions[i];
            if (!TryResolve(pos, out _, out var d)) continue;
            // 信号を出す定義が 1 つも無ければ、受信はどこも 0
            if (_hasEmitters) received[i] = SignalCalculator.ReceivedAt(_world, pos, emittedAt);
            var dirs = _neighborDirs[d];
            if (dirs.Length > 0) neighbors[i] = CollectNeighbors(pos, dirs);
        }

        for (int i = 0; i < positions.Length; i++)
        {
            var pos = positions[i];
            if (touched.Contains(pos)) continue;
            if (!TryResolve(pos, out var chunk, out var def))
            {
                // 動きを持たないブロックに置き換わった位置、および未読み込みチャンクの位置は集合から外す。
                // 未読み込みチャンクの除去はエンジンのここで行う（ChunkManager 側は変更しない）。
                // 再読み込み時の再登録はチャンク読み込み側の責務。
                _active.Remove(pos);
                _actors.Remove(pos);
                continue;
            }
            // 読み取り専用チャンクの位置は動かさない。集合には残し、書き込み可能になれば再開する
            if (chunk.ReadOnly) continue;

            var before = CurrentOrInitial(chunk, pos, def);
            var blockBefore = chunk.Get(pos.LocalX, pos.Y, pos.LocalZ);
            _actors.Remove(pos, out var actor);
            if (!before.InteractPending) actor = null;
            var after = Step(def, pos, before, received[i], neighbors[i] ?? NoNeighbors, actor, touched, out var matched);
            // 条件がどれも成り立たず、時間や乱数にもよらない状態は、周りが変わるまで結果が同じなので眠らせる
            if (!matched && !before.InteractPending && after == before && OnlyReactsToChanges(def.States[before.CurrentState]))
                _active.Sleep(pos);
            // 作用でこのブロックが動いたときは、状態は MoveBlocks が遷移前のまま移動先へ運ぶ（重力の mod は、
            // これで移動先が元の状態に戻ることを使う）。空いた位置は下の分岐で状態を消すので、孤立した状態は残らない（#222）。
            if (chunk.Get(pos.LocalX, pos.Y, pos.LocalZ) != blockBefore)
            {
                // この位置のブロックが作用（replace）で置き換わった。古いブロックの状態は新しいブロックに持ち越さない。
                chunk.ClearBehaviorState(pos.LocalX, pos.Y, pos.LocalZ);
            }
            else if (after != before)
                chunk.SetBehaviorState(pos.LocalX, pos.Y, pos.LocalZ, after);
        }
    }

    /// <summary>
    /// 位置のブロックが今の状態で再生するアニメーションの ID。動きを持たない・未読み込み・指定なしなら null。
    /// 描画側が再生を切り替えるために使う。
    /// </summary>
    public string? CurrentAnimationId(WorldPos pos)
    {
        if (!TryResolve(pos, out var chunk, out var def)) return null;
        var s = CurrentOrInitial(chunk, pos, def);
        return def.States[s.CurrentState].Animation;
    }

    /// <summary>
    /// 位置のブロックの今の状態名。動きを持たない・未読み込みなら null。保存された状態が無ければ初期状態の名前。
    /// 確認用の検査が状態を読むために使う。
    /// </summary>
    public string? CurrentStateName(WorldPos pos)
    {
        if (!TryResolve(pos, out var chunk, out var def)) return null;
        return CurrentOrInitial(chunk, pos, def).CurrentState;
    }

    /// <summary>
    /// 位置のブロックが今の状態で再生するアニメーションと、その開始時刻（状態に入ってからの経過秒）。
    /// アニメーションを持たない状態・動きを持たない・未読み込みなら null。再読み込み後も保存された経過から続きを出せる。
    /// </summary>
    public AnimationPlayback? CurrentPlayback(WorldPos pos)
    {
        if (!TryResolve(pos, out var chunk, out var def)) return null;
        var s = CurrentOrInitial(chunk, pos, def);
        var anim = def.States[s.CurrentState].Animation;
        return anim is null ? null : new AnimationPlayback(anim, s.TicksInState / (float)TicksPerSecond);
    }

    /// <summary>1 ブロック分の状態を 1 ティック進めた結果を返す。</summary>
    private BlockBehaviorState Step(
        BehaviorDefinition def, WorldPos pos, BlockBehaviorState s, int receivedSignal,
        NeighborInfo?[] neighbors, PlayerState? actor, HashSet<WorldPos> touched,
        out bool matched)
    {
        matched = false;
        var state = def.States[s.CurrentState];

        // (2) TicksInState を 1 増やす。ただしこの状態のタイマーの最大値で止める。
        // タイマーを持たない状態では増やさないので、何も起きないティックは状態を変えない
        int cap = MaxTimer(state);
        int ticks = s.TicksInState < cap ? s.TicksInState + 1 : s.TicksInState;

        var next = new BlockBehaviorState(s.CurrentState, ticks, s.InteractPending, receivedSignal);

        // (3) 遷移を上から評価し、最初に満たされたものへ 1 回だけ遷移する
        foreach (var t in state.Transitions)
        {
            var onEnter = def.States[t.To].OnEnter;
            // 操作者の持ち物・数値を使う遷移は、操作者がいなければ not の中でも評価せずに飛ばす
            if (actor is null && (UsesActor(t.When) || onEnter.Any(e => e is TakeEffect or GiveEffect or DamageEffect or RestoreHungerEffect or StatEffect or SetRespawnEffect)))
                continue;
            if (!Evaluate(t.When, next, neighbors, pos, actor, _modSeeds[def]))
                continue;
            matched = true;

            // 遷移先に入ったときの作用を計画する。失敗なら何も変えずにこの遷移を飛ばし、次の遷移を評価する
            if (onEnter.Count > 0)
            {
                var reasons = new List<string>();
                var plan = _planner.TryPlan(pos, onEnter, actor, reasons);
                foreach (var reason in reasons)
                    if (_warned.Add(reason)) _warnings.Add(reason);
                if (plan is null)
                {
                    // 理由が無い失敗（未読み込み・動かせないブロック・持ち物不足など）も黙って次の遷移へ行かない（#165 項目1・#128）
                    if (reasons.Count == 0)
                    {
                        var generic = $"({pos.X}, {pos.Y}, {pos.Z}) の状態 {t.To} への作用が今は行えないため、遷移を飛ばしました";
                        if (_warned.Add(generic)) _warnings.Add(generic);
                    }
                    continue;
                }
                ApplyPlan(plan, actor, touched);
            }

            next = next with { CurrentState = t.To, TicksInState = 0 };
            break;
        }

        // (4) 右クリックのフラグを消す
        return next with { InteractPending = false };
    }

    /// <summary>計画された編集を世界に適用し、触れた位置と移動記録を残す。</summary>
    private void ApplyPlan(IReadOnlyList<PlannedEdit> plan, PlayerState? actor, HashSet<WorldPos> touched)
    {
        foreach (var edit in plan)
        {
            switch (edit)
            {
                case MoveEdit move:
                    _world.MoveBlocks(move.Moves.Select(m => (m.From, m.To)).ToArray());
                    foreach (var m in move.Moves)
                    {
                        Motions.Add(new MotionRecord(m.From, m.To, m.BlockId, TickCount, m.Ticks));
                        touched.Add(m.From);
                        touched.Add(m.To);
                        // まだ使われていないクリックはブロックと一緒に動くので、操作者も移す
                        if (_actors.Remove(m.From, out var moved)) _actors[m.To] = moved;
                        else _actors.Remove(m.To);
                    }
                    break;
                case PlaceEdit place:
                    _world.SetBlock(place.Pos, place.BlockId, place.Facing);
                    touched.Add(place.Pos);
                    _actors.Remove(place.Pos);
                    break;
                case ItemEdit item:
                    // 計画は actor がいるときだけ ItemEdit を作る
                    if (item.Delta > 0) actor!.Add(item.Item, item.Delta);
                    else actor!.TryTake(item.Item, -item.Delta);
                    break;
                case DamageEdit damage:
                    // 計画は actor がいるときだけ DamageEdit を作る
                    actor!.ReduceHealth(damage.Amount);
                    break;
                case RestoreHungerEdit restore:
                    // 計画は actor がいるときだけ RestoreHungerEdit を作る
                    actor!.RestoreHunger(restore.Amount);
                    break;
                case StatEdit stat:
                    // 計画は actor がいるときだけ StatEdit を作る
                    actor!.AddStat(stat.Stat, stat.Add);
                    break;
                case RespawnEdit respawn:
                    // 計画は actor がいるときだけ RespawnEdit を作る
                    actor!.RespawnPosition = respawn.Pos;
                    break;
            }
        }
    }

    private bool Evaluate(Condition c, BlockBehaviorState s, NeighborInfo?[] neighbors, WorldPos pos, PlayerState? actor, ulong modSeed) => c switch
    {
        TimerCondition t => s.TicksInState >= t.Ticks,
        SignalAtLeastCondition sig => s.ReceivedSignal >= sig.Level,
        PlayerInteractCondition => s.InteractPending,
        PlayerOnCondition => StandingProbe?.Invoke(pos) ?? false,
        ChanceCondition ch => ChanceHash(_seed, modSeed, pos, _worldTick, _chanceSalts[ch]) % (uint)ch.Den < (uint)ch.Num,
        AllCondition all => EvaluateAll(all.Items, s, neighbors, pos, actor, modSeed),
        AnyCondition any => EvaluateAny(any.Items, s, neighbors, pos, actor, modSeed),
        NotCondition n => !Evaluate(n.Inner, s, neighbors, pos, actor, modSeed),
        HasItemCondition has => actor!.Count(has.Item) >= has.Count,
        StatBelowCondition sb => actor!.TryGetStat(sb.Stat, out var stat) && stat < sb.Value,
        NeverCondition => false,
        NeighborCondition nb => MatchNeighbor(nb, neighbors),
        _ => throw new InvalidOperationException($"未対応の条件です: {c.GetType().Name}"),
    };

    // 周り（隣のブロック・状態・受信信号・右クリック）が変わったときだけ結果が変わる条件か
    private static bool OnlyReactsToChanges(StateDefinition state) => state.Transitions.All(t => OnlyReactsToChanges(t.When));

    private static bool OnlyReactsToChanges(Condition c) => c switch
    {
        NeighborCondition or SignalAtLeastCondition or PlayerInteractCondition or HasItemCondition or NeverCondition => true,
        AllCondition all => all.Items.All(OnlyReactsToChanges),
        AnyCondition any => any.Items.All(OnlyReactsToChanges),
        NotCondition n => OnlyReactsToChanges(n.Inner),
        _ => false,
    };

    private bool EvaluateAll(IReadOnlyList<Condition> items, BlockBehaviorState s, NeighborInfo?[] neighbors, WorldPos pos, PlayerState? actor, ulong modSeed)
    {
        for (int i = 0; i < items.Count; i++)
            if (!Evaluate(items[i], s, neighbors, pos, actor, modSeed)) return false;
        return true;
    }

    private bool EvaluateAny(IReadOnlyList<Condition> items, BlockBehaviorState s, NeighborInfo?[] neighbors, WorldPos pos, PlayerState? actor, ulong modSeed)
    {
        for (int i = 0; i < items.Count; i++)
            if (Evaluate(items[i], s, neighbors, pos, actor, modSeed)) return true;
        return false;
    }

    private static bool UsesActor(Condition c) => c switch
    {
        HasItemCondition or StatBelowCondition => true,
        AllCondition all => all.Items.Any(UsesActor),
        AnyCondition any => any.Items.Any(UsesActor),
        NotCondition n => UsesActor(n.Inner),
        _ => false,
    };

    /// <summary>
    /// 乱数の値 r = hash(worldSeed, modSeed, x, y, z, tick, salt)（System.Random は使わない）。
    /// 戻り値は 0 以上 2^32 未満で、chance は r % Den &lt; Num で判定する。
    /// </summary>
    internal static uint ChanceHash(long worldSeed, ulong modSeed, WorldPos pos, long tick, int salt)
    {
        ulong h = Mix64((ulong)worldSeed);
        h = Mix64(h ^ modSeed);
        h = Mix64(h ^ (uint)pos.X);
        h = Mix64(h ^ (uint)pos.Y);
        h = Mix64(h ^ (uint)pos.Z);
        h = Mix64(h ^ (ulong)tick);
        h = Mix64(h ^ (uint)salt);
        return (uint)(h >> 32);
    }

    /// <summary>定義 ID の UTF-8 バイト列の FNV-1a（64 bit）。実行ごとに変わる string.GetHashCode は使わない。</summary>
    internal static ulong ModSeed(string definitionId)
    {
        ulong h = 0xCBF29CE484222325UL;
        foreach (var b in System.Text.Encoding.UTF8.GetBytes(definitionId))
            h = unchecked((h ^ b) * 0x100000001B3UL);
        return h;
    }

    // SplitMix64 の仕上げ関数（全単射なので、入力の違いが出力に残る）
    private static ulong Mix64(ulong z)
    {
        unchecked
        {
            z ^= z >> 30;
            z *= 0xBF58476D1CE4E5B9UL;
            z ^= z >> 27;
            z *= 0x94D049BB133111EBUL;
            z ^= z >> 31;
            return z;
        }
    }

    /// <summary>条件を再帰的にたどり、chance 条件に深さ優先の順で番号を振る。</summary>
    private void AssignSalts(Condition c, ref int next)
    {
        switch (c)
        {
            case ChanceCondition ch: _chanceSalts[ch] = next++; break;
            case NotCondition n: AssignSalts(n.Inner, ref next); break;
            case AllCondition all: foreach (var i in all.Items) AssignSalts(i, ref next); break;
            case AnyCondition any: foreach (var i in any.Items) AssignSalts(i, ref next); break;
        }
    }

    /// <summary>集めておいた隣の情報と照らす。</summary>
    private bool MatchNeighbor(NeighborCondition nb, NeighborInfo?[] neighbors)
    {
        if ((uint)nb.Dir >= (uint)neighbors.Length || neighbors[(int)nb.Dir] is not { } info) return false;
        if (nb.Block is not null && _world.Registry.Get(info.BlockId).Name != nb.Block) return false;
        if (nb.State is not null && info.State != nb.State) return false;
        return true;
    }

    /// <summary>条件を再帰的にたどり、neighbor の dir を集める。</summary>
    private static void CollectDirs(Condition c, HashSet<NeighborDir> dirs)
    {
        switch (c)
        {
            case NeighborCondition nb: dirs.Add(nb.Dir); break;
            case NotCondition n: CollectDirs(n.Inner, dirs); break;
            case AllCondition all: foreach (var i in all.Items) CollectDirs(i, dirs); break;
            case AnyCondition any: foreach (var i in any.Items) CollectDirs(i, dirs); break;
        }
    }

    /// <summary>
    /// 位置の隣を、ティック開始時のワールドから引く。相対方向は自分の向きで絶対方向に直す
    /// （向きが無ければ North として扱う）。結果のキーは条件に書かれた dir のまま。
    /// </summary>
    private NeighborInfo?[] CollectNeighbors(WorldPos pos, NeighborDir[] dirs)
    {
        var facing = _world.GetFacing(pos) ?? Facing.North;
        var result = new NeighborInfo?[NeighborDirCount];
        foreach (var dir in dirs)
        {
            var np = DirectionMath.Offset(pos, DirectionMath.Resolve(dir, facing));
            // 高さ範囲外・未読み込みチャンクは Air で状態なし（GetBlock が 0 を返し、TryResolve が false になる）
            string? state = null;
            if (TryResolve(np, out var chunk, out var def))
                state = CurrentOrInitial(chunk, np, def).CurrentState;
            result[(int)dir] = new NeighborInfo(_world.GetBlock(np), state);
        }
        return result;
    }

    /// <summary>状態の遷移条件に含まれるタイマーの最大値（無ければ 0）。</summary>
    private static int MaxTimer(StateDefinition state)
    {
        int max = 0;
        foreach (var t in state.Transitions) max = Math.Max(max, MaxTimer(t.When));
        return max;
    }

    private static int MaxTimer(Condition c) => c switch
    {
        TimerCondition t => Math.Max(0, t.Ticks),
        AllCondition all => all.Items.Select(MaxTimer).DefaultIfEmpty(0).Max(),
        AnyCondition any => any.Items.Select(MaxTimer).DefaultIfEmpty(0).Max(),
        NotCondition n => MaxTimer(n.Inner),
        _ => 0,
    };

    /// <summary>その位置のブロックが出す信号。今の状態の Signal、無ければ 0。</summary>
    private int EmittedAt(WorldPos pos)
    {
        if (!TryResolve(pos, out var chunk, out var def)) return 0;
        var s = CurrentOrInitial(chunk, pos, def);
        return def.States[s.CurrentState].Signal ?? 0;
    }

    /// <summary>位置のチャンクが読み込み済みで、ブロックが動きを持つときだけ true。</summary>
    private bool TryResolve(WorldPos pos, out Chunk chunk, out BehaviorDefinition def)
    {
        chunk = null!;
        def = null!;
        if (pos.Y < 0 || pos.Y >= Chunk.Height) return false;
        var c = _world.GetChunk(pos.Chunk);
        if (c is null) return false;
        if (!_behaviorByBlock.TryGetValue(c.Get(pos.LocalX, pos.Y, pos.LocalZ), out var d)) return false;
        if (!_neighborDirs.ContainsKey(d)) Register(d);
        chunk = c;
        def = d;
        return true;
    }

    /// <summary>保存された状態を返す。無い、または定義に無い状態名なら初期状態を返す。</summary>
    private static BlockBehaviorState CurrentOrInitial(Chunk chunk, WorldPos pos, BehaviorDefinition def)
    {
        var stored = chunk.GetBehaviorState(pos.LocalX, pos.Y, pos.LocalZ);
        if (stored is { } s && def.States.ContainsKey(s.CurrentState)) return s;
        return new BlockBehaviorState(def.Initial, 0, stored?.InteractPending ?? false, stored?.ReceivedSignal ?? 0);
    }

    /// <summary>信号の値が 0〜15 にあり、状態名が全て定義されていることを確かめる。</summary>
    private static void Validate(BehaviorDefinition def)
    {
        if (!def.States.ContainsKey(def.Initial))
            throw new ArgumentException($"{def.Id}: 初期状態 {def.Initial} が定義されていない。");
        foreach (var (name, state) in def.States)
        {
            if (state.Signal is { } sig)
                CheckSignal(sig, $"{def.Id}: 状態 {name} の signal");
            foreach (var t in state.Transitions)
            {
                if (!def.States.ContainsKey(t.To))
                    throw new ArgumentException($"{def.Id}: 遷移先 {t.To} が定義されていない。");
                CheckCondition(t.When, def.Id, name);
            }
            foreach (var effect in state.OnEnter) CheckEffect(effect, def.Id, name);
        }
    }

    private static void CheckEffect(StateEffect effect, string defId, string stateName)
    {
        switch (effect)
        {
            case PushEffect p:
                CheckRange(p.Limit, 1, EffectLimits.MaxPushLimit, "Limit", $"{defId}: 状態 {stateName} の push の limit");
                CheckRange(p.Ticks, 1, EffectLimits.MaxTicks, "Ticks", $"{defId}: 状態 {stateName} の push の ticks");
                break;
            case RetractEffect r:
                CheckRange(r.Pull, 0, 1, "Pull", $"{defId}: 状態 {stateName} の retract の pull");
                CheckRange(r.Ticks, 1, EffectLimits.MaxTicks, "Ticks", $"{defId}: 状態 {stateName} の retract の ticks");
                break;
            case FallEffect f:
                CheckRange(f.Ticks, 1, EffectLimits.MaxTicks, "Ticks", $"{defId}: 状態 {stateName} の fall の ticks");
                break;
            case TakeEffect t:
                CheckRange(t.Count, 1, EffectLimits.MaxItemCount, "Count", $"{defId}: 状態 {stateName} の take の count");
                break;
            case GiveEffect g:
                CheckRange(g.Count, 1, EffectLimits.MaxItemCount, "Count", $"{defId}: 状態 {stateName} の give の count");
                break;
            case AreaReplaceEffect ar:
                CheckRange(ar.Radius, 1, EffectLimits.MaxAreaRadius, "Radius", $"{defId}: 状態 {stateName} の area_replace の radius");
                break;
            case DamageEffect d:
                CheckRange(d.Amount, 1, EffectLimits.MaxDamage, "Amount", $"{defId}: 状態 {stateName} の damage の amount");
                break;
            case RestoreHungerEffect rh:
                CheckRange(rh.Amount, 1, EffectLimits.MaxHunger, "Amount", $"{defId}: 状態 {stateName} の restore_hunger の amount");
                break;
            case StatEffect se:
                if (se.Add == 0) throw new ArgumentException($"{defId}: 状態 {stateName} の stat の add は 0 にできない。");
                CheckRange(se.Add, -EffectLimits.MaxItemCount, EffectLimits.MaxItemCount, "Add", $"{defId}: 状態 {stateName} の stat の add");
                break;
            case SetRespawnEffect s:
                CheckRange(s.Up, 1, EffectLimits.MaxRespawnUp, "Up", $"{defId}: 状態 {stateName} の set_respawn の up");
                break;
            case SpreadEffect sp:
                CheckRange(sp.Into.Count, 1, EffectLimits.MaxSpreadInto, "Into", $"{defId}: 状態 {stateName} の spread の into の個数");
                break;
        }
    }

    private static void CheckRange(int value, int min, int max, string paramName, string what)
    {
        if (value < min || value > max)
            throw new ArgumentOutOfRangeException(paramName, value, $"{what} は {min}〜{max} の範囲で指定する。");
    }

    private static void CheckCondition(Condition c, string defId, string stateName)
    {
        switch (c)
        {
            case SignalAtLeastCondition s:
                CheckSignal(s.Level, $"{defId}: 状態 {stateName} の signal_at_least");
                break;
            case TimerCondition t when t.Ticks < 1 || t.Ticks > EffectLimits.MaxTimerTicks:
                throw new ArgumentException($"{defId}: 状態 {stateName} の timer は 1 以上 {EffectLimits.MaxTimerTicks} 以下の整数である必要があります。");
            case AllCondition all:
                if (all.Items.Count == 0)
                    throw new ArgumentException($"{defId}: 状態 {stateName} の all は空でない配列である必要があります。");
                foreach (var i in all.Items) CheckCondition(i, defId, stateName);
                break;
            case AnyCondition any:
                if (any.Items.Count == 0)
                    throw new ArgumentException($"{defId}: 状態 {stateName} の any は空でない配列である必要があります。");
                foreach (var i in any.Items) CheckCondition(i, defId, stateName);
                break;
            case NotCondition n:
                CheckCondition(n.Inner, defId, stateName);
                break;
            case HasItemCondition h:
                CheckRange(h.Count, 1, EffectLimits.MaxItemCount, "Count", $"{defId}: 状態 {stateName} の has の count");
                break;
            case StatBelowCondition sb when sb.Stat.Length == 0 || sb.Value < 0:
                throw new ArgumentException($"{defId}: 状態 {stateName} の stat_below が不正です（stat: {sb.Stat}、値は 0 以上の整数）。");
            case ChanceCondition ch:
                CheckRange(ch.Den, 1, EffectLimits.MaxChanceDen, "Den", $"{defId}: 状態 {stateName} の chance の den");
                CheckRange(ch.Num, 0, ch.Den, "Num", $"{defId}: 状態 {stateName} の chance の num");
                break;
            case NeighborCondition nb when nb.Block is null && nb.State is null:
                throw new ArgumentException($"{defId}: 状態 {stateName} の neighbor は block か state の少なくとも一方が必要。");
        }
    }

    private static void CheckSignal(int value, string what)
    {
        if (value < SignalCalculator.MinSignal || value > SignalCalculator.MaxSignal)
            throw new ArgumentOutOfRangeException(nameof(value), value, $"{what} は 0〜15 の範囲で指定する。");
    }
}
