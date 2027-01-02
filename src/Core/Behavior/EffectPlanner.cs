namespace SandBox.Core;

/// <summary>計画された 1 マスの移動。</summary>
public sealed record PlannedMove(WorldPos From, WorldPos To, ushort BlockId, int Ticks);

/// <summary>計画された編集。</summary>
public abstract record PlannedEdit;

/// <summary>複数の移動（列の遠い側から先に並べる）。</summary>
public sealed record MoveEdit(IReadOnlyList<PlannedMove> Moves) : PlannedEdit;

/// <summary>ブロックの設置。BlockId 0 はそのマスを消す。</summary>
public sealed record PlaceEdit(WorldPos Pos, ushort BlockId, Facing Facing) : PlannedEdit;

/// <summary>持ち物の増減。Delta が負なら取り出し、正なら追加。</summary>
public sealed record ItemEdit(string Item, int Delta) : PlannedEdit;

/// <summary>操作者の体力を減らす。量は正の値のみ（ReduceHealth に渡す）。</summary>
public sealed record DamageEdit(int Amount) : PlannedEdit;

/// <summary>操作者の空腹を回復する。量は正の値のみ（RestoreHunger に渡す）。</summary>
public sealed record RestoreHungerEdit(int Amount) : PlannedEdit;

/// <summary>操作者の数値を増減する。</summary>
public sealed record StatEdit(string Stat, int Add) : PlannedEdit;

/// <summary>操作者のリスポーン地点を Pos にする。</summary>
public sealed record RespawnEdit(WorldPos Pos) : PlannedEdit;

/// <summary>作用（push / retract / take / give / damage / set_respawn）を、ワールドも持ち物も書き換えずに計画する。</summary>
public sealed class EffectPlanner
{
    private readonly World _world;
    private readonly ItemRegistry _items;
    private readonly RecipeRegistry _recipes;

    /// <summary>items / recipes を省くと空の登録簿を使う（craft は何も作れない）。</summary>
    public EffectPlanner(World world, ItemRegistry? items = null, RecipeRegistry? recipes = null)
    {
        _world = world;
        _items = items ?? new ItemRegistry();
        _recipes = recipes ?? new RecipeRegistry();
    }

    /// <summary>set_respawn が世界の上端を超えるときの警告。復帰位置は変えない。</summary>
    public const string TopOfWorldRespawnWarning =
        "set_respawn: 復帰位置が世界の上端（Y=255）を超えるため、復帰位置を変えません（基準のマスの上が無い）";

    /// <summary>set_respawn の復帰位置の上に立てる場所が無いときの警告。復帰位置は変えない（#492）。</summary>
    public const string NoStandableRespawnWarning =
        "set_respawn: 復帰位置の上に立てる場所（空気で、下が固体）が無いため、復帰位置を変えません";


    /// <summary>
    /// 作用を順に計画する。1 つでも失敗すれば null。成功なら（空でもよい）編集の列。ワールドも持ち物も一切書き換えない。
    /// actor は take / give の対象。null なら take / give は失敗する。
    /// warnings を渡すと、失敗の理由（例: set_respawn が上端を超える）を追記する。
    /// </summary>
    public IReadOnlyList<PlannedEdit>? TryPlan(WorldPos origin, IReadOnlyList<StateEffect> effects, PlayerState? actor = null, List<string>? warnings = null)
    {
        // この計画の中で増減した後の個数
        var counts = new Dictionary<string, int>();
        var facing = _world.GetFacing(origin) ?? Facing.North;
        var overlay = new Dictionary<WorldPos, ushort>();
        var edits = new List<PlannedEdit>();
        foreach (var effect in effects)
        {
            switch (effect)
            {
                case PushEffect push:
                    if (!PlanPush(origin, facing, push, overlay, edits, warnings)) return null;
                    break;
                case RetractEffect retract:
                    PlanRetract(origin, facing, retract, overlay, edits, warnings);
                    break;
                case FallEffect fall:
                    if (!PlanFall(origin, facing, fall, overlay, edits)) return null;
                    break;
                case ReplaceEffect replace:
                    // 底の固定マスは置き換えられないので、置換が通らない。後続の収穫も起こさないよう計画ごと失敗させる（#435）
                    if (IsLockedFloor(origin, overlay)) return null;
                    // 読み込み時に存在しないブロックは捨てているので、ここで見つからなければ何もしない（fill と同じ扱い）
                    if (_world.Registry.TryIdOf(replace.Block, out var targetId))
                    {
                        edits.Add(new PlaceEdit(origin, targetId, facing));
                        overlay[origin] = targetId;
                    }
                    break;
                case SpreadEffect spread:
                    // 広がれなくても失敗にはしない（遷移は成立する）。置くのは、計画の中で今このブロックがあるマスの ID
                    PlanSpread(origin, facing, spread, overlay, edits);
                    break;
                case AreaReplaceEffect area:
                    // 起点は replace と同じく、ロックされた床なら計画ごと失敗させる（#435）
                    if (IsLockedFloor(origin, overlay)) return null;
                    // 読み込み時に存在しないブロックは捨てているので、ここで見つからなければ何もしない（replace と同じ扱い）
                    if (_world.Registry.TryIdOf(area.Block, out var areaId))
                    {
                        // 起点以外は、読み込み済みで、ロックされた床でないマスだけ置き換える（床は飛ばす）
                        foreach (var cell in CellsWithin(origin, area.Radius))
                        {
                            if (!IsLoaded(cell) || IsLockedFloor(cell, overlay)) continue;
                            edits.Add(new PlaceEdit(cell, areaId, facing));
                            overlay[cell] = areaId;
                        }
                    }
                    break;
                case TakeEffect take:
                    if (actor is null) return null;
                    // 0 以下の個数は計画しない（負は取り出しが追加に化け、0 は 0 の編集を残すため）（#466）
                    if (take.Count <= 0) return null;
                    var have = counts.TryGetValue(take.Item, out var h) ? h : actor.Count(take.Item);
                    if (have < take.Count) return null;
                    counts[take.Item] = have - take.Count;
                    edits.Add(new ItemEdit(take.Item, -take.Count));
                    break;
                case GiveEffect give:
                    if (actor is null) return null;
                    // 0 以下の個数は計画しない（負の付与は TryTake に化けて黙って失敗するため）（#466）
                    if (give.Count <= 0) return null;
                    var held = counts.TryGetValue(give.Item, out var g) ? g : actor.Count(give.Item);
                    // 上限（EffectLimits.MaxItemCount）を超える付与は計画しない（一部だけ入れることもしない）
                    if ((long)held + give.Count > EffectLimits.MaxItemCount) return null;
                    counts[give.Item] = (int)Math.Min((long)held + give.Count, int.MaxValue);
                    edits.Add(new ItemEdit(give.Item, give.Count));
                    break;
                case CraftEffect craft:
                    // 操作者の持ち物を使うので、いなければ計画しない。作れるレシピが無ければ失敗（何も積まない）
                    if (actor is null) return null;
                    if (!TryPlanCraft(craft.Station, actor, counts, edits)) return null;
                    break;
                case DamageEffect damage:
                    // 操作者がいなければ体力を減らす相手がいないので計画しない。0 以下の量も計画しない
                    if (actor is null) return null;
                    if (damage.Amount <= 0) return null;
                    edits.Add(new DamageEdit(damage.Amount));
                    break;
                case RestoreHungerEffect restore:
                    // 操作者がいなければ空腹を回復する相手がいないので計画しない。0 以下の量も計画しない
                    if (actor is null) return null;
                    if (restore.Amount <= 0) return null;
                    edits.Add(new RestoreHungerEdit(restore.Amount));
                    break;
                case StatEffect stat:
                    // 操作者がいなければ増減する相手がいないので計画しない
                    if (actor is null) return null;
                    edits.Add(new StatEdit(stat.Stat, stat.Add));
                    break;
                case SetRespawnEffect respawn:
                    // 操作者がいなければ地点を書き換える相手がいないので計画しない。範囲外の高さも計画しない
                    if (actor is null) return null;
                    if (respawn.Up < 1 || respawn.Up > EffectLimits.MaxRespawnUp) return null;
                    // 復帰位置が世界の外（上端を超える）なら、Y を丸めず失敗させる。丸めると基準のマス（固体）の中に復帰するため
                    if (origin.Y + respawn.Up > Chunk.Height - 1)
                    {
                        warnings?.Add(TopOfWorldRespawnWarning);
                        return null;
                    }
                    // 復帰位置は立てる場所（空気で、下が固体）にする。固体の中なら、同じ列の上へ最初の立てる場所を選ぶ（#492）。無ければ失敗
                    var spot = RespawnSpot.Resolve(_world, new WorldPos(origin.X, origin.Y + respawn.Up, origin.Z));
                    if (spot is null)
                    {
                        warnings?.Add(NoStandableRespawnWarning);
                        return null;
                    }
                    edits.Add(new RespawnEdit(spot.Value));
                    break;
            }
        }
        return edits;
    }

    /// <summary>中心から Radius 以内（ユークリッド距離）の全マス。中心を含む。順序は x, y, z の順で決まる（計画を毎回同じにするため）。</summary>
    private static IEnumerable<WorldPos> CellsWithin(WorldPos center, int radius)
    {
        var r2 = radius * radius;
        for (var dx = -radius; dx <= radius; dx++)
        for (var dy = -radius; dy <= radius; dy++)
        for (var dz = -radius; dz <= radius; dz++)
            if (dx * dx + dy * dy + dz * dz <= r2)
                yield return new WorldPos(center.X + dx, center.Y + dy, center.Z + dz);
    }

    /// <summary>
    /// station に一致するレシピを ID 順に調べ、材料がそろい完成品が入る最初の 1 件の取り出しと付与を積む。
    /// 作れるものが無ければ false で、edits と counts は変えない。
    /// </summary>
    private bool TryPlanCraft(string station, PlayerState actor, Dictionary<string, int> counts, List<PlannedEdit> edits)
    {
        int Held(string item) => counts.TryGetValue(item, out var h) ? h : actor.Count(item);

        foreach (var recipe in _recipes.All)
        {
            if (recipe.Station != station) continue;

            // 個数 0 の材料行は何も動かさないので、計画にも判定にも入れない（0 の持ち物編集を残さない）
            var ingredients = recipe.Ingredients
                .Where(i => i.Count > 0)
                .Select(i => (Name: _items.Get(i.Item).Name, Count: i.Count))
                .ToList();
            var resultName = _items.Get(recipe.Result.Item).Name;
            var resultCount = recipe.Result.Count;

            // 同じ品目が複数行にあれば、行ごとではなく品目ごとに合算して数える（例: 原木×2 と 原木×2 は原木 4）
            var totals = new Dictionary<string, long>();
            foreach (var (name, count) in ingredients)
                totals[name] = (totals.TryGetValue(name, out var sum) ? sum : 0) + count;

            // 材料がそろっているか
            if (totals.Any(t => Held(t.Key) < t.Value)) continue;

            // 材料を減らした後の完成品の個数が int の上限を超えるなら作らない（材料も失わない）
            var consumedResult = ingredients.Where(i => i.Name == resultName).Sum(i => (long)i.Count);
            if (Held(resultName) - consumedResult + resultCount > int.MaxValue) continue;
            // 完成品を入れた後の個数が上限（EffectLimits.MaxItemCount）を超えるなら作らない（材料も失わない）
            if (Held(resultName) - consumedResult + resultCount > EffectLimits.MaxItemCount) continue;

            foreach (var (name, total) in totals)
            {
                // 上の判定で total ≤ 持ち数 が確かめてあるので、int に収まる
                counts[name] = Held(name) - (int)total;
                edits.Add(new ItemEdit(name, -(int)total));
            }
            // 完成品の個数が 0 なら何も付与しない（0 の付与編集を残さない）
            if (resultCount > 0)
            {
                counts[resultName] = Held(resultName) + resultCount;
                edits.Add(new ItemEdit(resultName, resultCount));
            }
            return true;
        }
        return false;
    }

    private bool PlanPush(WorldPos origin, Facing facing, PushEffect push,
        Dictionary<WorldPos, ushort> overlay, List<PlannedEdit> edits, List<string>? warnings)
    {
        var dir = DirectionMath.Resolve(push.Dir, facing);
        var c1 = DirectionMath.Offset(origin, dir);

        // c1 から空気に当たるまでの列を集める。
        var column = new List<WorldPos>();
        var cell = c1;
        while (true)
        {
            if (!IsLoaded(cell)) return false;
            var id = Read(cell, overlay);
            if (id == 0) break;
            if (!_world.Registry.Get(id).Movable) return false;
            // 底の固定マスは動かせないので、列に 1 つでもあれば押せない
            if (IsLockedFloor(cell, overlay)) return false;
            column.Add(cell);
            if (column.Count > push.Limit)
            {
                // 黙って動かないと理由が分からないので知らせる（Issue #128）
                warnings?.Add($"({origin.X}, {origin.Y}, {origin.Z}) の押し出しは、押す列が上限（{push.Limit} 個）を超えるため動きません");
                return false;
            }
            cell = DirectionMath.Offset(cell, dir);
        }

        if (column.Count > 0)
        {
            var moves = new List<PlannedMove>(column.Count);
            for (int i = column.Count - 1; i >= 0; i--)
            {
                var from = column[i];
                var to = DirectionMath.Offset(from, dir);
                var id = Read(from, overlay);
                moves.Add(new PlannedMove(from, to, id, push.Ticks));
                overlay[to] = id;
                overlay[from] = 0;
            }
            edits.Add(new MoveEdit(moves));
        }

        if (push.Fill != null && _world.Registry.TryIdOf(push.Fill, out var fillId))
        {
            edits.Add(new PlaceEdit(c1, fillId, facing));
            overlay[c1] = fillId;
        }
        return true;
    }

    /// <summary>
    /// 向きの隣が into のどれかのブロックなら、そこへこのブロックと同じ ID を置く。隣が未読み込み・底の固定マス・into に無い・
    /// 自分が空気（計画の中で消えている）なら何もしない。
    /// </summary>
    private void PlanSpread(WorldPos origin, Facing facing, SpreadEffect spread,
        Dictionary<WorldPos, ushort> overlay, List<PlannedEdit> edits)
    {
        var dir = DirectionMath.Resolve(spread.Dir, facing);
        var target = DirectionMath.Offset(origin, dir);
        if (!IsLoaded(target) || IsLockedFloor(target, overlay)) return;
        var self = Read(origin, overlay);
        if (self == 0) return;
        var here = Read(target, overlay);
        // into の名前は読み込み時に存在するものだけが残る（ModLoader）。ここで見つからない名前は一致しない
        var matches = spread.Into.Any(name => _world.Registry.TryIdOf(name, out var id) && id == here);
        if (!matches) return;

        edits.Add(new PlaceEdit(target, self, facing));
        overlay[target] = self;
    }

    /// <summary>
    /// 向きの隣が読み込み済みの空気なら、このブロックを 1 マス移す。隣が空気でない・読み込まれていない・動かせないなら失敗（遷移を取りやめる）。
    /// 読み込まれていない隣は空気として扱わない（チャンク境界で落ちて消えないように）。
    /// </summary>
    private bool PlanFall(WorldPos origin, Facing facing, FallEffect fall,
        Dictionary<WorldPos, ushort> overlay, List<PlannedEdit> edits)
    {
        var dir = DirectionMath.Resolve(fall.Dir, facing);
        var target = DirectionMath.Offset(origin, dir);
        if (!IsLoaded(origin) || !IsLoaded(target)) return false;
        if (IsLockedFloor(origin, overlay)) return false;
        var id = Read(origin, overlay);
        if (id == 0 || !_world.Registry.Get(id).Movable) return false;
        if (Read(target, overlay) != 0) return false;

        edits.Add(new MoveEdit(new[] { new PlannedMove(origin, target, id, fall.Ticks) }));
        overlay[target] = id;
        overlay[origin] = 0;
        return true;
    }

    /// <summary>
    /// 消すブロックが向きの隣に無いとき（または未読み込みのとき）は何も消さない。遷移は成立させ、理由だけ警告する（#141）。
    /// 警告は push の上限超過（#128）と同じく、warnings を渡したときだけ追記する。
    /// </summary>
    private void PlanRetract(WorldPos origin, Facing facing, RetractEffect retract,
        Dictionary<WorldPos, ushort> overlay, List<PlannedEdit> edits, List<string>? warnings)
    {
        var dir = DirectionMath.Resolve(retract.Dir, facing);
        var c1 = DirectionMath.Offset(origin, dir);
        ushort clearId = 0;
        if (retract.Clear != null && !_world.Registry.TryIdOf(retract.Clear, out clearId))
        {
            warnings?.Add(RetractMissingWarning(origin, retract.Clear));
            return;
        }
        // clear を省いたときは何も消さず、c1 が空気の場合だけ先を引ける。
        if (!IsLoaded(c1) || Read(c1, overlay) != clearId)
        {
            // clear を書いたのに、そこに消すブロックが無い（または読み込まれていない）のは、黙って何もしないと分からないので知らせる
            if (retract.Clear != null) warnings?.Add(RetractMissingWarning(origin, retract.Clear));
            return;
        }
        // c1 が底の固定マスなら、消せないので何もしない（先の c2 も引かない）
        if (IsLockedFloor(c1, overlay)) return;

        // clear が空気（ID 0）なら消すものが無いので書かない（Issue #162）
        if (clearId != 0)
        {
            edits.Add(new PlaceEdit(c1, 0, Facing.North));
            overlay[c1] = 0;
        }

        if (retract.Pull != 1) return;
        var c2 = DirectionMath.Offset(c1, dir);
        if (!IsLoaded(c2)) return;
        var id = Read(c2, overlay);
        if (id == 0 || !_world.Registry.Get(id).Movable) return;
        if (IsLockedFloor(c2, overlay)) return;
        edits.Add(new MoveEdit(new[] { new PlannedMove(c2, c1, id, retract.Ticks) }));
        overlay[c1] = id;
        overlay[c2] = 0;
    }

    private static string RetractMissingWarning(WorldPos origin, string clear)
        => $"({origin.X}, {origin.Y}, {origin.Z}) の引き込みは、消すブロック {clear} が向きの隣に無い（または読み込まれていない）ため、何も消しません";

    private ushort Read(WorldPos p, Dictionary<WorldPos, ushort> overlay)
        => overlay.TryGetValue(p, out var id) ? id : _world.GetBlock(p);

    /// <summary>底の保護が有効で、この計画の中で見た値が y=0 の空気でないなら true（World.IsFloorLocked の計画版）。</summary>
    private bool IsLockedFloor(WorldPos p, Dictionary<WorldPos, ushort> overlay)
        => _world.ProtectFloor && p.Y == 0 && Read(p, overlay) != 0;

    /// <summary>Y が 0〜255 でチャンクが読み込み済みなら true。</summary>
    private bool IsLoaded(WorldPos p)
        => p.Y >= 0 && p.Y < Chunk.Height && _world.GetChunk(p.Chunk) is { ReadOnly: false };
}
