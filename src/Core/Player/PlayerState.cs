using System.Collections.ObjectModel;

namespace SandBox.Core;

/// <summary>
/// プレイヤーの状態（最小）。体力・空腹・位置を持ち、Respawn() で体力と空腹の初期値とリスポーン地点へ戻す。
/// 体力 0 で死亡し、<see cref="TickRespawn"/> を <see cref="RespawnDelayTicks"/> 回呼ぶと復帰する（Issue #309）。
/// 空腹は <see cref="AdvanceHungerTicks"/> で tick により減る（Issue #310）。
/// 体力は <see cref="AdvanceHealthTicks"/> で、空腹が 0 の間は減り（今ある唯一のダメージ源）、18 以上の間は回復する。食べ物はまだ無い。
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

    // 体力の変化に届かなかった tick 数と、その向き（-1 は飢餓、+1 は回復、0 は変化なし）。保存しない。
    private int _healthTickRemainder;
    private int _healthTickDirection;

    // 空腹の減少に届かなかった tick 数。保存しない（読み込み後は 0 から数え直す）。
    private int _hungerTickRemainder;

    /// <param name="worldSpawn">世界の出発地点（最初のリスポーン地点）。</param>
    /// <param name="inventory">保存されていたインベントリ。省略（null）のときは空。</param>
    /// <param name="statDefs">数値の定義。省略（null）のときは定義なし（数値は空で、死亡しない）。</param>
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
        Health = Math.Clamp(health ?? InitialHealth, 0, MaxHealthValue);
        Hunger = Math.Clamp(hunger ?? InitialHunger, 0, MaxHungerValue);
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

        RespawnCountdown = Health == 0 ? Math.Clamp(respawnCountdown ?? RespawnDelayTicks, 1, RespawnDelayTicks) : 0;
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

    // 数値の定義と値。定義が無ければ null と空。保存は world.json の別項目で、ここでは扱わない。
    private readonly StatRegistry? _statDefs;
    private readonly Dictionary<string, int> _stats = new();

    /// <summary>
    /// 数値の現在値（ID → 値）。読み取り専用。増減は <see cref="AddStat"/> で行う。定義の無い保存値も残る。
    /// </summary>
    public IReadOnlyDictionary<string, int> Stats { get; }

    /// <summary>数値 <paramref name="id"/> の現在値。無ければ 0。</summary>
    public int Stat(string id) => _stats.TryGetValue(id, out var v) ? v : 0;

    /// <summary>
    /// 数値 <paramref name="id"/> を add だけ変える。定義が無い ID・死亡中は何もしない。
    /// 結果は定義の Min〜Max に丸める。
    /// </summary>
    public void AddStat(string id, int add)
    {
        if (IsDead || _statDefs == null || !_statDefs.TryGet(id, out var def))
        {
            return;
        }

        _stats[id] = (int)Math.Clamp((long)Stat(id) + add, def.Min, def.Max);
    }

    /// <summary>
    /// 数値のリスポーン用の一時記録。数値の倒れている間、復帰までの残り tick。生存中は null。保存しない。
    /// </summary>
    public int? RespawnIn { get; set; }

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

    /// <summary>現在の体力。</summary>
    public int Health { get; private set; }

    /// <summary>最大体力。</summary>
    public int MaxHealth => MaxHealthValue;

    /// <summary>
    /// 死亡中かどうか。体力が 0（旧 API）か、リスポーンのある数値が Min 以下（新 API）のとき true。復帰まで true。
    /// </summary>
    public bool IsDead => Health == 0 || IsStatDead;

    // 数値のどれかが、リスポーンを持つ定義で Min 以下（新 API の死亡）。
    private bool IsStatDead => _statDefs != null && _statDefs.All.Any(IsStatDepleted);

    // リスポーンを持つ定義で、値が Min 以下のもの。
    private bool IsStatDepleted(StatDefinition d) => d.RespawnAfter is not null && Stat(d.Id) <= d.Min;

    /// <summary>復帰地点を立てる場所へ解決する関数（Issue #492）。null を返したら、復帰地点をそのまま使う（チャンク未読込など）。</summary>
    public Func<WorldPos, WorldPos?>? RespawnResolver { get; set; }

    /// <summary>復帰までの残り tick。生存中は 0。保存しない。</summary>
    public int RespawnCountdown { get; private set; }

    /// <summary>現在の空腹（満タンが最大値、0 が空）。</summary>
    public int Hunger { get; private set; }

    /// <summary>最大の空腹。</summary>
    public int MaxHunger => MaxHungerValue;

    /// <summary>条件 stat_below で名前を指定できる操作者の数値。名前から値を読む。</summary>
    public static readonly IReadOnlyDictionary<string, Func<PlayerState, int>> StatReaders =
        new Dictionary<string, Func<PlayerState, int>>(StringComparer.Ordinal)
        {
            ["health"] = p => p.Health,
            ["hunger"] = p => p.Hunger,
        };

    /// <summary>現在位置。</summary>
    public WorldPos Position { get; set; }

    /// <summary>
    /// 体力を amount だけ減らす。0 未満にはならない。0 になった時点で復帰のカウントを始める。
    /// amount が 0 以下のときは何もしない（このメソッドで回復はできない）。
    /// </summary>
    public void ReduceHealth(int amount)
    {
        if (amount <= 0 || IsDead)
        {
            return;
        }

        // 引き算の前に比較し、int.MinValue などでの溢れを避ける。
        Health = amount >= Health ? 0 : Health - amount;
        if (Health == 0)
        {
            RespawnCountdown = RespawnDelayTicks;
        }
    }

    /// <summary>
    /// 体力を amount だけ回復する。最大体力を超えない。
    /// amount が 0 以下のとき、および死亡中は何もしない（死亡からは <see cref="Respawn"/> で戻る）。
    /// </summary>
    public void RestoreHealth(int amount)
    {
        if (amount <= 0 || IsDead)
        {
            return;
        }

        // 足し算の前に比較し、int.MaxValue などでの溢れを避ける。
        Health = amount >= MaxHealth - Health ? MaxHealth : Health + amount;
    }

    /// <summary>空腹を amount だけ減らす。0 未満にはならない。amount が 0 以下のときは何もしない。</summary>
    public void ReduceHunger(int amount)
    {
        if (amount <= 0)
        {
            return;
        }

        Hunger = amount >= Hunger ? 0 : Hunger - amount;
    }

    /// <summary>
    /// 経過した tick 数を加え、1200 ticks ごとに <see cref="ReduceHunger"/> を 1 回呼ぶ。端数は次の呼び出しへ持ち越す。
    /// ticks が 0 以下のとき、および死亡中は何もしない（死亡中の tick は数えない）。
    /// </summary>
    public void AdvanceHungerTicks(int ticks)
    {
        if (ticks <= 0 || IsDead)
        {
            return;
        }

        long total = (long)_hungerTickRemainder + ticks;
        long points = total / HungerTicksPerPoint;
        _hungerTickRemainder = (int)(total % HungerTicksPerPoint);
        ReduceHunger((int)Math.Min(points, int.MaxValue));
    }

    /// <summary>
    /// 経過した tick 数を加え、80 ticks ごとに体力を 1 変える。空腹が 0 なら <see cref="ReduceHealth"/>、
    /// <see cref="RegenHungerThreshold"/> 以上で体力が減っていれば <see cref="RestoreHealth"/>。回復で空腹は減らない。
    /// 端数は次の呼び出しへ持ち越すが、条件が外れるか向きが変わると捨てる。向きは呼び出し時点の空腹で決める。
    /// ticks が 0 以下のとき、および死亡中は何もしない。
    /// </summary>
    public void AdvanceHealthTicks(int ticks)
    {
        if (ticks <= 0 || IsDead)
        {
            return;
        }

        var direction = Hunger == 0 ? -1 : Hunger >= RegenHungerThreshold && Health < MaxHealth ? 1 : 0;
        if (direction != _healthTickDirection)
        {
            _healthTickDirection = direction;
            _healthTickRemainder = 0;
        }

        if (direction == 0)
        {
            return;
        }

        long total = (long)_healthTickRemainder + ticks;
        var points = (int)(total / HealthTicksPerPoint);
        _healthTickRemainder = (int)(total % HealthTicksPerPoint);
        if (direction < 0)
        {
            ReduceHealth(points);
        }
        else
        {
            RestoreHealth(points);
        }
    }

    /// <summary>空腹を amount だけ回復する。最大値を超えない。amount が 0 以下のとき、および死亡中は何もしない。</summary>
    public void RestoreHunger(int amount)
    {
        if (amount <= 0 || IsDead)
        {
            return;
        }

        Hunger = amount >= MaxHunger - Hunger ? MaxHunger : Hunger + amount;
    }

    /// <summary>1 tick 分、復帰のカウントを進める。0 になったら <see cref="Respawn"/> する。生存中は何もしない。</summary>
    public void TickRespawn()
    {
        if (Health != 0)
        {
            // 数値の死亡（体力は 0 でない）。倒れた数値の RespawnAfter のうち最大を、最初の tick で RespawnIn に入れて数える。
            if (IsStatDead)
            {
                RespawnIn ??= _statDefs!.All.Where(IsStatDepleted).Select(d => d.RespawnAfter ?? 1).Max();
                RespawnIn--;
                if (RespawnIn <= 0)
                {
                    Respawn();
                }
            }

            return;
        }

        RespawnCountdown--;
        if (RespawnCountdown <= 0)
        {
            Respawn();
        }
    }

    /// <summary>体力と空腹を初期値に戻し、位置をリスポーン地点へ移す。復帰のカウントと、空腹と体力の tick の端数は消える。</summary>
    public void Respawn()
    {
        Health = InitialHealth;
        Hunger = InitialHunger;
        if (_statDefs != null)
        {
            foreach (var def in _statDefs.All)
            {
                _stats[def.Id] = def.Initial;
            }
        }

        RespawnIn = null;
        Position = RespawnResolver?.Invoke(RespawnPosition) ?? RespawnPosition;
        RespawnCountdown = 0;
        _hungerTickRemainder = 0;
        _healthTickRemainder = 0;
        _healthTickDirection = 0;
    }
}
