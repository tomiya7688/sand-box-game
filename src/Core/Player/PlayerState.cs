using System.Collections.ObjectModel;

namespace SandBox.Core;

/// <summary>
/// <see cref="PlayerState.AdvanceStatTicks"/> で、1 回の呼び出しが進める数値の範囲。
/// 1 tick は「リスポーンを持たない数値 → 復帰の処理（<see cref="PlayerState.TickRespawn"/>）→ リスポーンを持つ数値」の順に進める（空腹が先、体力が後）。
/// </summary>
public enum StatTickPhase
{
    /// <summary>全部の数値を、この呼び出しの前の値を条件にして進める。</summary>
    All,

    /// <summary>リスポーンを持たない数値だけを進める（復帰の処理より前）。</summary>
    BeforeRespawn,

    /// <summary>リスポーンを持つ数値だけを進める（復帰の処理より後）。BeforeRespawn のあとの値を条件にできる。</summary>
    AfterRespawn,
}

/// <summary>
/// プレイヤーの状態。位置、持ち物、数値（stat）、リスポーン地点を持つ。
/// 数値の定義は <see cref="StatRegistry"/>（mods/&lt;ns&gt;/stats の JSON）から来る。時間による変化は <see cref="AdvanceStatTicks"/>、
/// 作用による増減は <see cref="AddStat"/> で行う。リスポーンを持つ数値が Min 以下になると倒れ、
/// <see cref="RespawnCountdown"/> の tick 数の後に <see cref="Respawn"/> で全部の数値を初期値に戻す（Issue #309）。
/// </summary>
public sealed class PlayerState
{
    /// <summary>倒れた数値に RespawnAfter が無いときの復帰までの tick 数。設計 2026-12-28-player-survival-numbers 第 1 節。</summary>
    public const int RespawnDelayTicks = 60;

    private readonly StatRegistry? _statDefs;
    private readonly Dictionary<string, int> _stats = new();
    // 変化に届かなかった tick 数。キーは（数値の ID, 変化の番号）。条件が偽になった変化の分は捨てる。保存しない。
    private readonly Dictionary<(string Id, int Index), int> _changeRemainder = new();
    private readonly Dictionary<string, int> _inventory = new();
    // 復帰までの残り tick。生存中は null。死亡の時点で数え始め、保存と読込で引き継ぐ。
    private int? _respawnCountdown;

    /// <param name="worldSpawn">世界の出発地点（最初のリスポーン地点）。</param>
    /// <param name="inventory">保存されていたインベントリ。省略（null）のときは空。</param>
    /// <param name="statDefs">数値の定義。省略（null）のときは定義なし（数値は空で、死亡しない）。</param>
    /// <param name="savedStats">保存されていた数値（ID → 値）。定義のある ID は定義の範囲に丸める。定義の無い ID はそのまま残す。</param>
    /// <param name="bedSpawn">保存されていたベッドの地点。省略（null）のときは無し。</param>
    /// <param name="respawnCountdown">保存されていた復帰までの残り tick（#451）。死亡中だけ使い、省略（null）や範囲外は 1〜死亡の既定値に丸める。</param>
    public PlayerState(WorldPos worldSpawn, IReadOnlyDictionary<string, int>? inventory = null,
        StatRegistry? statDefs = null, IReadOnlyDictionary<string, int>? savedStats = null, WorldPos? bedSpawn = null,
        int? respawnCountdown = null)
    {
        Inventory = new ReadOnlyDictionary<string, int>(_inventory);
        Stats = new ReadOnlyDictionary<string, int>(_stats);
        WorldSpawn = worldSpawn;
        BedSpawn = bedSpawn;
        Position = RespawnPosition;
        _statDefs = statDefs;
        if (statDefs != null)
        {
            foreach (var def in statDefs.All)
            {
                _stats[def.Id] = def.Initial;
            }
        }

        if (savedStats != null)
        {
            foreach (var (id, value) in savedStats)
            {
                _stats[id] = statDefs != null && statDefs.TryGet(id, out var def) ? Math.Clamp(value, def.Min, def.Max) : value;
            }
        }

        if (IsDead)
        {
            var delay = DeathDelay();
            _respawnCountdown = Math.Clamp(respawnCountdown ?? delay, 1, delay);
        }

        if (inventory != null)
        {
            foreach (var (itemId, count) in inventory)
            {
                if (count <= 0)
                {
                    continue;
                }

                _inventory[itemId] = count;
            }
        }
    }

    /// <summary>
    /// 数値の現在値（ID → 値）。読み取り専用。増減は <see cref="AdvanceStatTicks"/> と <see cref="AddStat"/> で行う。定義の無い保存値も残る。
    /// </summary>
    public IReadOnlyDictionary<string, int> Stats { get; }

    /// <summary>数値 <paramref name="id"/> の現在値。無ければ 0。</summary>
    public int Stat(string id) => _stats.TryGetValue(id, out var v) ? v : 0;

    /// <summary>
    /// 数値 <paramref name="id"/> を add だけ変える。定義が無い ID・死亡中は何もしない。
    /// 結果は定義の Min〜Max に丸める。Min 以下になりリスポーンを持つ数値なら、ここで復帰のカウントを始める。
    /// </summary>
    public void AddStat(string id, int add)
    {
        if (IsDead || _statDefs == null || !_statDefs.TryGet(id, out var def))
        {
            return;
        }

        _stats[id] = (int)Math.Clamp((long)Stat(id) + add, def.Min, def.Max);
        StartRespawnIfDead();
    }

    /// <summary>
    /// 経過した tick 数を加え、各数値の変化（<see cref="StatChange"/>）を進める。変化は <see cref="StatChange.Every"/> tick ごとに <see cref="StatChange.Add"/> を加え、
    /// 端数は（数値 ID, 変化の番号）ごとに次の呼び出しへ持ち越す。条件が偽の変化、および向きに限界（増えるなら最大、減るなら最小）に達している変化は、
    /// 端数を捨てる（向きが変わったら数え直す）。条件は、この呼び出しの前の値で決める。
    /// ticks が 0 以下のとき、および死亡中は何もしない（死亡中の tick は数えない）。
    /// </summary>
    public void AdvanceStatTicks(int ticks, StatTickPhase phase = StatTickPhase.All)
    {
        if (ticks <= 0 || IsDead || _statDefs == null)
        {
            return;
        }

        var pending = new List<(string Id, int Min, int Max, long Delta)>();
        foreach (var def in _statDefs.All)
        {
            if (!InPhase(def, phase))
            {
                continue;
            }

            for (var i = 0; i < def.Change.Count; i++)
            {
                var change = def.Change[i];
                var key = (def.Id, i);
                var current = Stat(def.Id);
                var atLimit = change.Add > 0 ? current >= def.Max : current <= def.Min;
                if (atLimit || (change.When is { } when && !Holds(when)))
                {
                    _changeRemainder.Remove(key);
                    continue;
                }

                var total = (long)_changeRemainder.GetValueOrDefault(key) + ticks;
                _changeRemainder[key] = (int)(total % change.Every);
                var steps = total / change.Every;
                if (steps > 0)
                {
                    pending.Add((def.Id, def.Min, def.Max, (long)change.Add * steps));
                }
            }
        }

        foreach (var (id, min, max, delta) in pending)
        {
            _stats[id] = (int)Math.Clamp((long)Stat(id) + delta, min, max);
        }

        StartRespawnIfDead();
    }

    // 数値 def がこの段階で進むかどうか。リスポーンを持たない数値は BeforeRespawn、持つ数値は AfterRespawn。
    private static bool InPhase(StatDefinition def, StatTickPhase phase) => phase switch
    {
        StatTickPhase.BeforeRespawn => def.RespawnAfter is null,
        StatTickPhase.AfterRespawn => def.RespawnAfter is not null,
        _ => true,
    };

    /// <summary>条件（stat_below・not・all・any・has・never）を、この操作者の値で判定する。数値の変化の条件に使う。</summary>
    private bool Holds(Condition c) => c switch
    {
        StatBelowCondition sb => Stat(sb.Stat) < sb.Value,
        HasItemCondition has => Count(has.Item) >= has.Count,
        NotCondition n => !Holds(n.Inner),
        AllCondition all => all.Items.All(Holds),
        AnyCondition any => any.Items.Any(Holds),
        NeverCondition => false,
        _ => false,
    };

    /// <summary>
    /// 死亡中かどうか。リスポーンを持つ数値（<see cref="StatDefinition.RespawnAfter"/>）のどれかが Min 以下のとき true。復帰まで true。
    /// </summary>
    public bool IsDead => _statDefs != null && _statDefs.All.Any(IsDepleted);

    // リスポーンを持つ定義で、値が Min 以下のもの。
    private bool IsDepleted(StatDefinition d) => d.RespawnAfter is not null && Stat(d.Id) <= d.Min;

    // 倒れている数値の RespawnAfter の最大。無ければ既定値。
    private int DeathDelay()
    {
        if (_statDefs == null)
        {
            return RespawnDelayTicks;
        }

        var delays = _statDefs.All.Where(IsDepleted).Select(d => d.RespawnAfter!.Value).ToList();
        return delays.Count == 0 ? RespawnDelayTicks : delays.Max();
    }

    // 死亡中で、まだ数えていなければ数え始める。
    private void StartRespawnIfDead()
    {
        if (IsDead)
        {
            _respawnCountdown ??= DeathDelay();
        }
    }

    /// <summary>
    /// リスポーンを持つ数値の復帰地点を立てる場所へ解決する関数（Issue #492）。null を返したら、復帰地点をそのまま使う（チャンク未読込など）。
    /// </summary>
    public Func<WorldPos, WorldPos?>? RespawnResolver { get; set; }

    /// <summary>復帰までの残り tick。生存中は 0。</summary>
    public int RespawnCountdown => _respawnCountdown ?? 0;

    /// <summary>世界の出発地点（最初のリスポーン地点）。保存と <see cref="RespawnPosition"/> の土台。</summary>
    public WorldPos WorldSpawn { get; private set; }

    /// <summary>ベッドで設定したリスポーン地点。無ければ null。</summary>
    public WorldPos? BedSpawn { get; private set; }

    /// <summary>ベッドのリスポーン地点を設定する。</summary>
    public void SetBedSpawn(WorldPos pos) => BedSpawn = pos;

    /// <summary>
    /// インベントリ。キーはアイテム ID（例: "base:stone_item"）、値は個数。
    /// 読み取り専用。個数の増減は <see cref="Add"/> と <see cref="TryTake"/> だけで行う。個数 0 や負の項目は残さない。
    /// </summary>
    public IReadOnlyDictionary<string, int> Inventory { get; }

    /// <summary>itemId を count 個加える。count は 1 以上。合計は int の上限で止める。</summary>
    public void Add(string itemId, int count)
    {
        if (count < 1)
        {
            throw new ArgumentOutOfRangeException(nameof(count), count, "個数は 1 以上でなければならない。");
        }

        _inventory[itemId] = (int)Math.Min((long)Count(itemId) + count, int.MaxValue);
    }

    /// <summary>itemId の個数。持っていなければ 0。</summary>
    public int Count(string itemId) => Inventory.TryGetValue(itemId, out var n) ? n : 0;

    /// <summary>
    /// itemId を count 個取り出す。足りなければ何も変えず false を返す。count は 1 以上。
    /// </summary>
    public bool TryTake(string itemId, int count)
    {
        if (count < 1)
        {
            throw new ArgumentOutOfRangeException(nameof(count), count, "個数は 1 以上でなければならない。");
        }

        var have = Count(itemId);
        if (have < count)
        {
            return false;
        }

        if (have == count)
        {
            _inventory.Remove(itemId);
        }
        else
        {
            _inventory[itemId] = have - count;
        }
        return true;
    }

    /// <summary>
    /// リスポーン地点。ベッドの地点があればそれ、無ければ <see cref="WorldSpawn"/>。set は <see cref="WorldSpawn"/> を書き換える（set_respawn の作用、Issue #314）。
    /// </summary>
    public WorldPos RespawnPosition
    {
        get => BedSpawn ?? WorldSpawn;
        set => WorldSpawn = value;
    }

    /// <summary>現在位置。</summary>
    public WorldPos Position { get; set; }

    /// <summary>1 tick 分、復帰のカウントを進める。0 になったら <see cref="Respawn"/> する。生存中は何もしない。</summary>
    public void TickRespawn()
    {
        if (!IsDead)
        {
            _respawnCountdown = null;
            return;
        }

        StartRespawnIfDead();
        _respawnCountdown = RespawnCountdown - 1;
        if (_respawnCountdown <= 0)
        {
            Respawn();
        }
    }

    /// <summary>全部の数値を初期値に戻し、位置をリスポーン地点へ移す。復帰のカウントと、数値の変化の端数は消える。持ち物は残す。</summary>
    public void Respawn()
    {
        if (_statDefs != null)
        {
            foreach (var def in _statDefs.All)
            {
                _stats[def.Id] = def.Initial;
            }
        }

        _respawnCountdown = null;
        _changeRemainder.Clear();
        Position = RespawnResolver?.Invoke(RespawnPosition) ?? RespawnPosition;
    }
}
