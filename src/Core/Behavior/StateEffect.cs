namespace SandBox.Core;

/// <summary>状態に入ったときに起こす作用。Fill / Clear はブロック名の文字列（ID への解決は実行時）。</summary>
public abstract record StateEffect;

/// <summary>向きの隣へブロックを押し出す作用。Limit は一度に押せる最大数。</summary>
public sealed record PushEffect(NeighborDir Dir, int Limit, string? Fill, int Ticks) : StateEffect;

/// <summary>向きの隣のブロックを引き戻す作用。Pull は 0 か 1。</summary>
public sealed record RetractEffect(NeighborDir Dir, string? Clear, int Pull, int Ticks) : StateEffect;

/// <summary>
/// 向きの隣が空気なら、このブロックを 1 マス移す（重力）。隣が空気でなければ何もせず、遷移を取りやめる（積もる）。
/// 1 回の作用で動くのは 1 マスだけ。同じティックに列の上へ連鎖して落ちることはない（移動したブロックはそのティックに処理されない）。
/// Ticks は見た目の移動の時間（1〜20）。
/// </summary>
public sealed record FallEffect(NeighborDir Dir, int Ticks) : StateEffect;

/// <summary>このブロックの置かれたマスを、Block（ブロック名）のブロックに置き換える。ID への解決は実行時。</summary>
public sealed record ReplaceEffect(string Block) : StateEffect;

/// <summary>
/// 向きの隣が Into（ブロック名の一覧）のどれかなら、その隣のマスへこのブロックと同じブロックを置く（広がり・流れ）。
/// 置いた先は同じ行動定義なので、時間をかけて隣へ連鎖する。隣が Into に無い・読み込まれていない・底の固定マスなら何もしない（遷移は成立する）。
/// 1 回の作用で置くのは 1 マスだけ。ID への解決は実行時。
/// </summary>
public sealed record SpreadEffect(NeighborDir Dir, IReadOnlyList<string> Into) : StateEffect;

/// <summary>操作したプレイヤーの持ち物から Item を Count 個取り出す。足りなければ遷移ごと取りやめる。</summary>
public sealed record TakeEffect(string Item, int Count) : StateEffect;

/// <summary>操作したプレイヤーの持ち物に Item を Count 個加える。</summary>
public sealed record GiveEffect(string Item, int Count) : StateEffect;

/// <summary>操作したプレイヤーの持ち物で、Station（作業台の種類の ID）に一致するレシピを 1 件作る。レシピは ModLoader が mods/&lt;ns&gt;/recipes から読んで RecipeRegistry に登録し、実行は EffectPlanner の TryPlanCraft が計画する。作れるレシピが無ければ遷移ごと取りやめる。</summary>
public sealed record CraftEffect(string Station) : StateEffect;

/// <summary>操作したプレイヤーのリスポーン地点を、このブロックの位置から Up マス上にする。持ち物と同じく、操作者がいなければ遷移ごと取りやめる。</summary>
public sealed record SetRespawnEffect(int Up) : StateEffect;

/// <summary>このブロックの置かれたマスから Radius 以内（ユークリッド距離）の全マスを、Block（ブロック名）のブロックに置き換える。ロックされた床のマスは飛ばす。ID への解決は実行時。</summary>
public sealed record AreaReplaceEffect(int Radius, string Block) : StateEffect;

/// <summary>操作したプレイヤーの体力を Amount だけ減らす。持ち物と同じく、操作者がいなければ遷移ごと取りやめる。0 になれば死亡する。</summary>
public sealed record DamageEffect(int Amount) : StateEffect;

/// <summary>操作したプレイヤーの空腹を Amount だけ回復する。最大値を超えない。持ち物と同じく、操作者がいなければ遷移ごと取りやめる。</summary>
public sealed record RestoreHungerEffect(int Amount) : StateEffect;

/// <summary>操作したプレイヤーの数値 Stat（mods/&lt;ns&gt;/stats の ID か短い名前）を Add だけ増減する。定義の範囲に丸める。持ち物と同じく、操作者がいなければ遷移ごと取りやめる。</summary>
public sealed record StatEffect(string Stat, int Add) : StateEffect;

/// <summary>作用の上限値。</summary>
public static class EffectLimits
{
    public const int MaxPushLimit = 12;
    public const int MaxTicks = 20;
    /// <summary>set_respawn 作用の up の上限（マス）。</summary>
    public const int MaxRespawnUp = 8;
    /// <summary>area_replace 作用の radius の上限（マス）。半径内の全マスを計画するので、立方体の一辺が 2R+1 で止まるように小さく置く。</summary>
    public const int MaxAreaRadius = 4;
    /// <summary>spread 作用の into に並べられるブロックの数の上限。</summary>
    public const int MaxSpreadInto = 8;
    /// <summary>damage 作用の 1 回の上限。最大体力と同じ（1 回で必ず死ぬ値まで）。</summary>
    public const int MaxDamage = PlayerState.MaxHealthValue;
    /// <summary>restore_hunger 作用の 1 回の上限。最大空腹と同じ。</summary>
    public const int MaxHunger = PlayerState.MaxHungerValue;
    /// <summary>条件 timer（TimerCondition）の ticks だけの上限（tick）。作用の push / retract の ticks には使わず、その上限は MaxTicks。設計: 72000（1 時間）。</summary>
    public const int MaxTimerTicks = 72000;
    public const int MaxItemCount = 9999;
    public const int MaxChanceDen = 1000000;
}
