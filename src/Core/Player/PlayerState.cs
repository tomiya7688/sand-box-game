using System.Collections.ObjectModel;

namespace SandBox.Core;

/// <summary>
/// プレイヤーの状態（最小）。数値（stat）・持ち物・位置を持つ。数値は mods/&lt;ns&gt;/stats の定義（<see cref="StatRegistry"/>）で決まる。
/// 体力と空腹は、短い名前が health / hunger の数値（<see cref="Health"/>・<see cref="Hunger"/>、Issue #310）。
/// <see cref="StatDefinition.RespawnAfter"/> を持つ数値が下限になると死亡し、<see cref="TickRespawn"/> を繰り返すと復帰する（Issue #309）。
/// 時間による増減は <see cref="AdvanceStatTicks"/> が定義の change に従って行う。
/// </summary>
public sealed class PlayerState
{
    public const int InitialHealth = 20;
    public const int MaxHealthValue = 20;

    // 設計 2026-12-28-player-survival-numbers 第 2 節。比較元の他のゲームの値は記憶に基づく（Web では未確認）。実機確認なし（NOT RUN）。
    public const int InitialHunger = 20;
    public const int MaxHungerValue = 20;

    /// <summary>死亡からリスポーンまでの tick 数（設計 2026-12-28-player-survival-numbers 第 1 節）。</summary>
    public const int RespawnDelayTicks = 60;

    /// <summary>空腹が 1 下がるまでの tick 数。設計 2026-12-28-player-survival-numbers 第 2 節。</summary>
    public const int HungerTicksPerPoint = 1200;

    /// <summary>飢餓ダメージと自然回復で体力が 1 変わるまでの tick 数。設計 2026-12-28-player-survival-numbers の飢餓ダメージと回復の速さ。</summary>
    public const int HealthTicksPerPoint = 80;

    /// <summary>自然回復が起きる空腹の下限。</summary>
    public const int RegenHungerThreshold = 18;

    // 定義（ID の順）と、体力・空腹の定義（無ければ null）。
    private readonly StatRegistry _statDefs;
    private readonly IReadOnlyList<StatDefinition> _defs;
    private readonly StatDefinition? _health;
    private readonly StatDefinition? _hunger;

    // change ごとの、増減に届かなかった tick 数（キーは数値の ID と change の番号）。保存しない（読み込み後は 0 から数え直す）。
    private readonly Dictionary<(string Id, int Index), int> _tickRemainders = new();

    /// <param name="worldSpawn">世界の出発地点（最初のリスポーン地点）。</param>
    /// <param name="inventory">保存されていたインベントリ。省略（null）のときは空。</param>
    /// <param name="statDefs">数値の定義。省略（null）のときは <see cref="StatRegistry.BuiltIn"/>（体力と空腹）。</param>
    /// <param name="savedStats">保存されていた数値。定義のある ID は 定義の範囲に丸める。定義の無い ID はそのまま残す。</param>
    /// <param name="bedSpawn">保存されていたベッドの地点。省略（null）のときは無し。</param>
    /// <param name="health">旧の体力（ライブ呼び出し元と既存テスト用）。省略（null）のときは初期値。範囲外は 0〜最大に丸める。0 のときは死亡中として、復帰のカウントを最初から始める。</param>
    /// <param name="hunger">旧の空腹（ライブ呼び出し元と既存テスト用）。省略（null）のときは初期値。範囲外は 0〜最大に丸める。</param>
    /// <param name="respawnCountdown">保存されていた復帰までの残り tick（#451）。体力 0 のときだけ使い、省略（null）や範囲外は 1〜<see cref="RespawnDelayTicks"/> に丸める。省略時は最初から数える。</param>
    /// <remarks>
    /// 旧の health / hunger を位置引数の 3, 4 番目に置くオーバーロードは、既存の呼び出し（引数 1 つだけ）と曖昧になるため作らない（CS0121）。
    /// health / hunger / respawnCountdown は末尾の名前付き引数として残す。
    /// </remarks>
    public PlayerState(WorldPos worldSpawn, IReadOnlyDictionary<string, int>? inventory = null,
        StatRegistry? statDefs = null, IReadOnlyDictionary<string, int>? savedStats = null, WorldPos? bedSpawn = null,
        int? health = null, int? hunger = null, int? respawnCountdown = null)
    {
        Inventory = new ReadOnlyDictionary<string, int>(_inventory);
        Stats = new ReadOnlyDictionary<string, int>(_stats);
        WorldSpawn = worldSpawn;
        BedSpawn = bedSpawn;
        Position = RespawnPosition;
        _statDefs = statDefs ?? StatRegistry.BuiltIn();
        _defs = _statDefs.All;
        _health = _statDefs.TryResolve("health", out var healthDef) ? healthDef : null;
        _hunger = _statDefs.TryResolve("hunger", out var hungerDef) ? hungerDef : null;
        foreach (var def in _defs)
        {
            _stats[def.Id] = def.Initial;
        }

        if (savedStats != null)
        {
            foreach (var (id, value) in savedStats)
            {
                _stats[id] = _statDefs.TryGet(id, out var def) ? Math.Clamp(value, def.Min, def.Max) : value;
            }
        }

        // world.json の旧い欄（Health / Hunger）は、体力と空腹の数値に読み込む
        if (health is { } h && _health != null) _stats[_health.Id] = Math.Clamp(h, _health.Min, _health.Max);
        if (hunger is { } g && _hunger != null) _stats[_hunger.Id] = Math.Clamp(g, _hunger.Min, _hunger.Max);

        if (IsDead)
        {
            var after = DepletedRespawnAfter;
            RespawnCountdown = Math.Clamp(respawnCountdown ?? after, 1, after);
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

    private readonly Dictionary<string, int> _stats = new();

    /// <summary>
    /// 数値の現在値（ID → 値）。読み取り専用。増減は <see cref="AddStat"/> で行う。定義の無い保存値も残る。
    /// </summary>
    public IReadOnlyDictionary<string, int> Stats { get; }

    /// <summary>数値 <paramref name="name"/>（ID か短い名前）の現在値。無ければ 0。</summary>
    public int Stat(string name)
    {
        if (TryGetStat(name, out var value)) return value;
        return _stats.TryGetValue(name, out var saved) ? saved : 0;
    }

    /// <summary>定義のある数値 <paramref name="name"/>（ID か短い名前）の現在値を取り出す。定義が無ければ false。</summary>
    public bool TryGetStat(string name, out int value)
    {
        value = 0;
        if (!_statDefs.TryResolve(name, out var def)) return false;
        value = _stats[def.Id];
        return true;
    }

    /// <summary>
    /// 数値 <paramref name="name"/> を add だけ変える。定義が無い数値・死亡中は何もしない。
    /// 結果は定義の Min〜Max に丸める。
    /// </summary>
    public void AddStat(string name, int add)
    {
        if (IsDead || !_statDefs.TryResolve(name, out var def))
        {
            return;
        }

        Change(def, add);
    }

    // 丸めて書く。この変更で死亡したら、復帰のカウントを始める。
    private void Change(StatDefinition def, long add)
    {
        var wasDead = IsDead;
        _stats[def.Id] = (int)Math.Clamp(_stats[def.Id] + add, def.Min, def.Max);
        if (!wasDead && IsDead)
        {
            RespawnCountdown = DepletedRespawnAfter;
        }
    }

    // 下限になっている数値の RespawnAfter のうち最大。
    private int DepletedRespawnAfter => _defs.Where(IsStatDepleted).Max(d => d.RespawnAfter!.Value);

    /// <summary>体力を保存する値。体力の定義が無ければ null（保存済みの値を書き換えない）。</summary>
    public int? HealthToSave => _health == null ? null : Health;

    /// <summary>空腹を保存する値。空腹の定義が無ければ null（保存済みの値を書き換えない）。</summary>
    public int? HungerToSave => _hunger == null ? null : Hunger;

    /// <summary>体力と空腹以外の数値の保存値（定義の無い保存値も含む）。無ければ null。</summary>
    public IReadOnlyDictionary<string, int>? ExtraStatsToSave
    {
        get
        {
            var extra = _stats.Where(s => s.Key != _health?.Id && s.Key != _hunger?.Id)
                .ToDictionary(s => s.Key, s => s.Value, StringComparer.Ordinal);
            return extra.Count == 0 ? null : extra;
        }
    }

    /// <summary>画面に出す数値（定義と現在値）。ID の順。</summary>
    public IEnumerable<(StatDefinition Def, int Value)> DefinedStats => _defs.Select(d => (d, _stats[d.Id]));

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

    private readonly Dictionary<string, int> _inventory = new();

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

    /// <summary>現在の体力。体力の定義が無ければ <see cref="InitialHealth"/> のまま。</summary>
    public int Health => _health == null ? InitialHealth : _stats[_health.Id];

    /// <summary>最大体力。</summary>
    public int MaxHealth => _health?.Max ?? MaxHealthValue;

    /// <summary>
    /// 死亡中かどうか。復帰（<see cref="StatDefinition.RespawnAfter"/>）を持つ数値のどれかが下限のとき true。復帰まで true。
    /// </summary>
    public bool IsDead => _defs.Any(IsStatDepleted);

    // リスポーンを持つ定義で、値が Min 以下のもの。
    private bool IsStatDepleted(StatDefinition d) => d.RespawnAfter is not null && _stats[d.Id] <= d.Min;

    /// <summary>復帰地点を立てる場所へ解決する関数（Issue #492）。null を返したら、復帰地点をそのまま使う（チャンク未読み込みなど）。</summary>
    public Func<WorldPos, WorldPos?>? RespawnResolver { get; set; }

    /// <summary>復帰までの残り tick。生存中は 0。保存しない。</summary>
    public int RespawnCountdown { get; private set; }

    /// <summary>現在の空腹（満タンが最大値、0 が空）。空腹の定義が無ければ <see cref="InitialHunger"/> のまま。</summary>
    public int Hunger => _hunger == null ? InitialHunger : _stats[_hunger.Id];

    /// <summary>最大の空腹。</summary>
    public int MaxHunger => _hunger?.Max ?? MaxHungerValue;

    /// <summary>現在位置。</summary>
    public WorldPos Position { get; set; }

    /// <summary>
    /// 体力を amount だけ減らす。下限より小さくはならない。下限になった時点で復帰のカウントを始める。
    /// amount が 0 以下のときは何もしない（このメソッドで回復はできない）。
    /// </summary>
    public void ReduceHealth(int amount)
    {
        if (amount <= 0 || IsDead || _health == null)
        {
            return;
        }

        Change(_health, -(long)amount);
    }

    /// <summary>
    /// 体力を amount だけ回復する。最大体力を超えない。
    /// amount が 0 以下のとき、および死亡中は何もしない（死亡からは <see cref="Respawn"/> で戻る）。
    /// </summary>
    public void RestoreHealth(int amount)
    {
        if (amount <= 0 || IsDead || _health == null)
        {
            return;
        }

        Change(_health, amount);
    }

    /// <summary>空腹を amount だけ減らす。下限より小さくはならない。amount が 0 以下のときは何もしない。</summary>
    public void ReduceHunger(int amount)
    {
        if (amount <= 0 || _hunger == null)
        {
            return;
        }

        Change(_hunger, -(long)amount);
    }

    /// <summary>空腹を amount だけ回復する。最大値を超えない。amount が 0 以下のとき、および死亡中は何もしない。</summary>
    public void RestoreHunger(int amount)
    {
        if (amount <= 0 || IsDead || _hunger == null)
        {
            return;
        }

        Change(_hunger, amount);
    }

    /// <summary>経過した tick 数だけ、全部の数値の change を進める。ticks が 0 以下のとき、および死亡中は何もしない。</summary>
    public void AdvanceStatTicks(int ticks) => Advance(ticks, _defs);

    /// <summary>空腹の change だけを進める。</summary>
    public void AdvanceHungerTicks(int ticks)
    {
        if (_hunger != null) Advance(ticks, new[] { _hunger });
    }

    /// <summary>体力の change だけを進める。</summary>
    public void AdvanceHealthTicks(int ticks)
    {
        if (_health != null) Advance(ticks, new[] { _health });
    }

    // 条件はすべて呼び出し時点の値で判定してから、まとめて適用する（定義の順で結果が変わらないように）。
    // 条件つきの change は、条件が外れるか、端でそれ以上変えられない間は端数を捨てる。条件の無い change は持ち越す。
    private void Advance(int ticks, IReadOnlyList<StatDefinition> defs)
    {
        if (ticks <= 0 || IsDead)
        {
            return;
        }

        var plan = new List<(StatDefinition Def, long Add)>();
        foreach (var def in defs)
        {
            for (var i = 0; i < def.Change.Count; i++)
            {
                var change = def.Change[i];
                var key = (def.Id, i);
                var blocked = change.When != null
                    && (!Holds(change.When) || (change.Add > 0 ? _stats[def.Id] >= def.Max : _stats[def.Id] <= def.Min));
                if (blocked)
                {
                    _tickRemainders.Remove(key);
                    continue;
                }

                long total = (long)_tickRemainders.GetValueOrDefault(key) + ticks;
                _tickRemainders[key] = (int)(total % change.Every);
                var points = total / change.Every;
                if (points > 0) plan.Add((def, points * change.Add));
            }
        }

        foreach (var (def, add) in plan)
        {
            Change(def, add);
        }
    }

    // 数値の change の条件（stat・all・any・not）。
    private bool Holds(Condition c) => c switch
    {
        StatCondition s => TryGetStat(s.Stat, out var v) && (s.AtLeast is not { } lo || v >= lo) && (s.AtMost is not { } hi || v <= hi),
        AllCondition all => all.Items.All(Holds),
        AnyCondition any => any.Items.Any(Holds),
        NotCondition not => !Holds(not.Inner),
        _ => false,
    };

    /// <summary>1 tick 分、復帰のカウントを進める。0 になったら <see cref="Respawn"/> する。生存中は何もしない。</summary>
    public void TickRespawn()
    {
        if (!IsDead)
        {
            return;
        }

        RespawnCountdown--;
        if (RespawnCountdown <= 0)
        {
            Respawn();
        }
    }

    /// <summary>
    /// 死亡中なら、数値を初期値に戻し、位置をリスポーン地点へ移す。復帰のカウントと、tick の端数は消える。
    /// 生存中の呼び出しは何もしない（Issue #381。生きたまま全回復や移動ができないように）。
    /// </summary>
    public void Respawn()
    {
        if (!IsDead)
        {
            return;
        }

        foreach (var def in _defs)
        {
            _stats[def.Id] = def.Initial;
        }

        Position = RespawnResolver?.Invoke(RespawnPosition) ?? RespawnPosition;
        RespawnCountdown = 0;
        _tickRemainders.Clear();
    }
}
