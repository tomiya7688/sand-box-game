using System.Text.Json;

namespace SandBox.Core;

/// <summary>行動定義 JSON の読み込みと検証。未知のキーを含め、違反は定義ごと捨てる。誤りの警告にはルートからの JSON パスを付ける。</summary>
internal static class BehaviorJson
{
    private const int MaxDepth = 16;
    private static readonly string[] Allowed = { "id", "initial", "states", "interact", "interact_items", "container" };
    private static readonly string[] ContainerAllowed = { "capacity" };
    private static readonly string[] StateAllowed = { "animation", "signal", "transitions", "on_enter" };
    private static readonly string[] EffectKeys = { "push", "retract", "fall", "take", "give", "replace", "area_replace", "craft", "damage", "restore_hunger", "set_respawn", "stat", "spread" };
    private static readonly string[] FallAllowed = { "dir", "ticks" };
    private static readonly string[] ReplaceAllowed = { "block" };
    private static readonly string[] SpreadAllowed = { "dir", "into" };
    private static readonly string[] AreaReplaceAllowed = { "radius", "block" };
    private static readonly string[] CraftAllowed = { "station" };
    private static readonly string[] ItemCountAllowed = { "item", "count" };
    private static readonly string[] DamageAllowed = { "amount" };
    private static readonly string[] RestoreHungerAllowed = { "amount" };
    private static readonly string[] SetRespawnAllowed = { "up" };
    private static readonly string[] StatAllowed = { "id", "add" };
    private static readonly string[] PushAllowed = { "dir", "limit", "fill", "ticks" };
    private static readonly string[] RetractAllowed = { "dir", "clear", "pull", "ticks" };
    private static readonly string[] TransitionAllowed = { "to", "when" };

    /// <param name="stats">stat_below と stat が指せる数値。省略（null）のときは <see cref="StatRegistry.BuiltIn"/>。</param>
    public static BehaviorDefinition? Parse(string json, out string error, List<string>? notes = null, StatRegistry? stats = null)
    {
        error = "";
        try
        {
            using var doc = JsonDocument.Parse(json);
            // System.Text.Json は重複キーを拒否せず後勝ちで読むので、どちらが正しいか分からないまま動かないよう先に拒否する
            var dupError = FindDuplicateKey(json);
            if (dupError is not null) { error = dupError; return null; }
            var root = doc.RootElement;
            if (root.ValueKind != JsonValueKind.Object) { error = "ルートがオブジェクトではありません"; return null; }
            if (JsonKeys.TryFindUnknown(root, Allowed, out var unknownKey))
            { error = JsonPath.Error("", $"未知のキーです: {unknownKey}"); return null; }

            if (!root.TryGetProperty("id", out var idEl) || idEl.ValueKind != JsonValueKind.String)
            { error = JsonPath.Error("id", "id が無いか文字列ではありません"); return null; }
            var id = idEl.GetString();
            if (!NamespacedId.TryParse(id, out _)) { error = JsonPath.Error("id", $"不正な ID です: {id}"); return null; }

            if (!root.TryGetProperty("initial", out var initEl) || initEl.ValueKind != JsonValueKind.String)
            { error = JsonPath.Error("initial", "initial が無いか文字列ではありません"); return null; }
            var initial = initEl.GetString()!;

            if (!root.TryGetProperty("states", out var statesEl) || statesEl.ValueKind != JsonValueKind.Object)
            { error = JsonPath.Error("states", "states が無いかオブジェクトではありません"); return null; }

            var states = new Dictionary<string, StateDefinition>();
            foreach (var prop in statesEl.EnumerateObject())
            {
                // 孤立サロゲートを含む名前は文字列として取り出せない（UTF-8 で表せず、黙って別の文字に変わるため）。理由を付けて拒否する。
                string stateName;
                try { stateName = prop.Name; }
                catch (InvalidOperationException) { error = JsonPath.Error("states", "状態名に孤立サロゲートが含まれています"); return null; }
                if (stateName.Length == 0) { error = JsonPath.Error("states", "状態名が空です"); return null; }
                if (System.Text.Encoding.UTF8.GetByteCount(stateName) > BehaviorDefinition.MaxStateNameBytes)
                { error = JsonPath.Error("states", $"状態名が長すぎます（UTF-8 で {BehaviorDefinition.MaxStateNameBytes} バイトまで）"); return null; }
                if (states.ContainsKey(stateName))
                { error = JsonPath.Error(JsonPath.Prop("states", stateName), $"状態名が重複しています: {stateName}"); return null; }
                var st = ParseState(prop.Value, stateName, JsonPath.Prop("states", stateName), notes, out error);
                if (st is null) return null;
                states[stateName] = st;
            }
            if (states.Count == 0) { error = JsonPath.Error("states", "states が空です"); return null; }
            if (!states.ContainsKey(initial)) { error = JsonPath.Error("initial", $"initial が存在しない状態を指しています: {initial}"); return null; }
            foreach (var (name, st) in states)
            {
                var ti = 0;
                foreach (var t in st.Transitions)
                {
                    if (!states.ContainsKey(t.To))
                    {
                        var toPath = JsonPath.Prop(JsonPath.Index(JsonPath.Prop(JsonPath.Prop("states", name), "transitions"), ti), "to");
                        error = JsonPath.Error(toPath, $"状態 {name} の遷移先が存在しません: {t.To}");
                        return null;
                    }
                    ti++;
                }
            }

            NoteAlwaysCycles(states, notes);

            stats ??= StatRegistry.BuiltIn();
            foreach (var (name, st) in states)
            {
                var referenced = st.Transitions.SelectMany(t => StatNames(t.When))
                    .Concat(st.OnEnter.OfType<StatEffect>().Select(e => e.Stat));
                foreach (var stat in referenced)
                {
                    if (stats.TryResolve(stat, out _)) continue;
                    error = JsonPath.Error(JsonPath.Prop("states", name), $"未知の stat です: {stat}");
                    return null;
                }
            }

            // 省略は false（右クリックは設置）。true / false 以外の値は誤りとして定義ごと捨てる
            var interact = false;
            if (root.TryGetProperty("interact", out var interactEl))
            {
                if (interactEl.ValueKind == JsonValueKind.True) interact = true;
                else if (interactEl.ValueKind != JsonValueKind.False)
                { error = JsonPath.Error("interact", "interact は true か false である必要があります"); return null; }
            }

            // 省略は空（持ち物に関係なく操作）。配列の各要素は文字列の ID でなければ定義ごと捨てる。解決は ModLoader が行う
            var interactItems = new List<string>();
            if (root.TryGetProperty("interact_items", out var itemsEl))
            {
                if (itemsEl.ValueKind != JsonValueKind.Array)
                { error = JsonPath.Error("interact_items", "interact_items は配列である必要があります"); return null; }
                var index = 0;
                foreach (var itemEl in itemsEl.EnumerateArray())
                {
                    var path = JsonPath.Index("interact_items", index);
                    index++;
                    if (itemEl.ValueKind != JsonValueKind.String)
                    { error = JsonPath.Error(path, "interact_items の要素は文字列である必要があります"); return null; }
                    var name = itemEl.GetString();
                    if (!NamespacedId.TryParse(name, out _))
                    { error = JsonPath.Error(path, $"interact_items の ID が不正です: {name}"); return null; }
                    interactItems.Add(name!);
                }
            }

            // 省略は容器ではない。"container": {"capacity": N}（1 以上、ContainerLimits.MaxCapacity 以下の整数）
            int? containerCapacity = null;
            if (root.TryGetProperty("container", out var containerEl))
            {
                if (containerEl.ValueKind != JsonValueKind.Object)
                { error = JsonPath.Error("container", "container がオブジェクトではありません"); return null; }
                if (JsonKeys.TryFindUnknown(containerEl, ContainerAllowed, out var unknownContainerKey))
                { error = JsonPath.Error("container", $"未知のキーです: {unknownContainerKey}"); return null; }
                var capacityPath = JsonPath.Prop("container", "capacity");
                if (!containerEl.TryGetProperty("capacity", out var capEl) || !capEl.TryGetInt32(out var cap)
                    || cap < 1 || cap > ContainerLimits.MaxCapacity)
                { error = JsonPath.Error(capacityPath, $"capacity は 1 から {ContainerLimits.MaxCapacity} までの整数である必要があります"); return null; }
                containerCapacity = cap;
            }

            return new BehaviorDefinition(id!, initial, states)
            {
                Interact = interact,
                InteractItemNames = interactItems,
                ContainerCapacity = containerCapacity,
            };
        }
        // GetString は不正なサロゲートで InvalidOperationException を投げる
        catch (Exception ex) when (ex is JsonException or InvalidOperationException)
        {
            error = "JSON 不正: " + ex.Message;
            return null;
        }
    }

    /// <summary>
    /// 同じオブジェクト内に同じキーがあれば、その場所（ルートからの JSON パス）を付けた理由を返す。無ければ null。
    /// skipRoot が true のときはルート直下の重複を見ない（ルートの重複は警告して後の値を使う、と決めた読み込み用）。入れ子は常に見る。
    /// </summary>
    internal static string? FindDuplicateKey(string json, bool skipRoot = false)
    {
        var reader = new Utf8JsonReader(System.Text.Encoding.UTF8.GetBytes(json), new JsonReaderOptions
        {
            MaxDepth = MaxDepth * 4,
            CommentHandling = JsonCommentHandling.Disallow,
        });
        // 開いている各コンテナ。オブジェクトは Keys を、配列は Index を使う。
        var stack = new Stack<(string Path, HashSet<string>? Keys, int Index, string? PendingName)>();
        try
        {
            while (reader.Read())
            {
                switch (reader.TokenType)
                {
                    case JsonTokenType.PropertyName:
                    {
                        var (path, keys, _, _) = stack.Peek();
                        var name = reader.GetString()!;
                        if (!keys!.Add(name) && !(skipRoot && stack.Count == 1))
                            return JsonPath.Error(path, $"キーが重複しています: {name}");
                        stack.Pop();
                        stack.Push((path, keys, 0, name));
                        break;
                    }
                    case JsonTokenType.StartObject:
                    case JsonTokenType.StartArray:
                    {
                        var valuePath = ChildPath(stack);
                        stack.Push(reader.TokenType == JsonTokenType.StartObject
                            ? (valuePath, new HashSet<string>(StringComparer.Ordinal), 0, null)
                            : (valuePath, null, 0, null));
                        break;
                    }
                    case JsonTokenType.EndObject:
                    case JsonTokenType.EndArray:
                        stack.Pop();
                        break;
                    default:
                        // 値（文字列・数・真偽・null）も配列の要素を 1 つ進める
                        if (stack.Count > 0 && stack.Peek().Keys is null) IncrementIndex(stack);
                        break;
                }
            }
        }
        catch (Exception ex) when (ex is JsonException or InvalidOperationException)
        {
            return null; // 不正な JSON は JsonDocument.Parse 側で既に拒否している
        }
        return null;
    }

    // 値の位置の JSON パスを返す。配列の要素なら添字を進める。
    private static string ChildPath(Stack<(string Path, HashSet<string>? Keys, int Index, string? PendingName)> stack)
    {
        if (stack.Count == 0) return "";
        var top = stack.Pop();
        string result;
        if (top.Keys is null)
        {
            result = JsonPath.Index(top.Path, top.Index);
            stack.Push((top.Path, null, top.Index + 1, null));
        }
        else
        {
            result = JsonPath.Prop(top.Path, top.PendingName!);
            stack.Push(top);
        }
        return result;
    }

    private static void IncrementIndex(Stack<(string Path, HashSet<string>? Keys, int Index, string? PendingName)> stack)
    {
        var top = stack.Pop();
        stack.Push((top.Path, null, top.Index + 1, null));
    }

    private static StateDefinition? ParseState(JsonElement el, string name, string path, List<string>? notes, out string error)
    {
        error = "";
        if (el.ValueKind != JsonValueKind.Object) { error = JsonPath.Error(path, $"状態 {name} がオブジェクトではありません"); return null; }

        if (JsonKeys.TryFindUnknown(el, StateAllowed, out var unknownKey))
        { error = JsonPath.Error(path, $"未知のキーです: {unknownKey}"); return null; }

        NoteIfNull(el, "animation", path, notes);
        NoteIfNull(el, "signal", path, notes);

        string? animation = null;
        if (el.TryGetProperty("animation", out var animEl) && animEl.ValueKind != JsonValueKind.Null)
        {
            if (animEl.ValueKind != JsonValueKind.String)
            { error = JsonPath.Error(JsonPath.Prop(path, "animation"), $"状態 {name} の animation が文字列ではありません"); return null; }
            animation = animEl.GetString();
        }

        int? signal = null;
        if (el.TryGetProperty("signal", out var sigEl) && sigEl.ValueKind != JsonValueKind.Null)
        {
            if (sigEl.ValueKind != JsonValueKind.Number || !sigEl.TryGetInt32(out var s) || s < 0 || s > 15)
            { error = JsonPath.Error(JsonPath.Prop(path, "signal"), "0〜15 の整数である必要があります"); return null; }
            signal = s;
        }

        var transitions = new List<Transition>();
        // 任意キーの null は省略と同じ扱い（Issue #60）
        NoteIfNull(el, "transitions", path, notes);
        if (el.TryGetProperty("transitions", out var trEl) && trEl.ValueKind != JsonValueKind.Null)
        {
            var trPath = JsonPath.Prop(path, "transitions");
            if (trEl.ValueKind != JsonValueKind.Array) { error = JsonPath.Error(trPath, $"状態 {name} の transitions が配列ではありません"); return null; }
            var ti = 0;
            foreach (var t in trEl.EnumerateArray())
            {
                var tPath = JsonPath.Index(trPath, ti++);
                if (t.ValueKind != JsonValueKind.Object) { error = JsonPath.Error(tPath, $"状態 {name} の遷移がオブジェクトではありません"); return null; }
                if (JsonKeys.TryFindUnknown(t, TransitionAllowed, out var unknownT))
                { error = JsonPath.Error(tPath, $"未知のキーです: {unknownT}"); return null; }
                if (!t.TryGetProperty("to", out var toEl) || toEl.ValueKind != JsonValueKind.String)
                { error = JsonPath.Error(JsonPath.Prop(tPath, "to"), $"状態 {name} の遷移に to がありません"); return null; }
                if (!t.TryGetProperty("when", out var whenEl))
                { error = JsonPath.Error(JsonPath.Prop(tPath, "when"), $"状態 {name} の遷移に when がありません"); return null; }
                var cond = ParseCondition(whenEl, JsonPath.Prop(tPath, "when"), 0, notes, out error);
                if (cond is null) return null;
                transitions.Add(new Transition(cond, toEl.GetString()!));
            }
        }
        IReadOnlyList<StateEffect> onEnter = Array.Empty<StateEffect>();
        NoteIfNull(el, "on_enter", path, notes);
        if (el.TryGetProperty("on_enter", out var onEnterEl) && onEnterEl.ValueKind != JsonValueKind.Null)
        {
            var parsed = ParseOnEnter(onEnterEl, JsonPath.Prop(path, "on_enter"), notes, out error);
            if (parsed is null) return null;
            onEnter = parsed;
        }
        return new StateDefinition(animation, signal, transitions) { OnEnter = onEnter };
    }

    private static List<StateEffect>? ParseOnEnter(JsonElement el, string path, List<string>? notes, out string error)
    {
        error = "";
        if (el.ValueKind != JsonValueKind.Array) { error = JsonPath.Error(path, "on_enter が配列ではありません"); return null; }
        var effects = new List<StateEffect>();
        var i = 0;
        foreach (var item in el.EnumerateArray())
        {
            var effect = ParseEffect(item, JsonPath.Index(path, i++), notes, out error);
            if (effect is null) return null;
            effects.Add(effect);
        }
        return effects;
    }

    private static StateEffect? ParseEffect(JsonElement el, string path, List<string>? notes, out string error)
    {
        error = "";
        if (el.ValueKind != JsonValueKind.Object) { error = JsonPath.Error(path, "作用がオブジェクトではありません"); return null; }
        if (JsonKeys.TryFindUnknown(el, EffectKeys, out var unknownKey))
        { error = JsonPath.Error(path, $"未知のキーです: {unknownKey}"); return null; }

        // 任意キーの null は省略と同じ扱い（Issue #60）。null のキーは「無い」として数える。
        string? key = null;
        foreach (var k in EffectKeys)
        {
            NoteIfNull(el, k, path, notes);
            if (!el.TryGetProperty(k, out var kv) || kv.ValueKind == JsonValueKind.Null) continue;
            if (key is not null) { error = JsonPath.Error(path, $"{key} と {k} はどちらか 1 つだけ指定してください"); return null; }
            key = k;
        }
        if (key is null) { error = JsonPath.Error(path, "push、retract、take、give、replace、craft のどれかが必要です"); return null; }
        var v = el.GetProperty(key);
        var keyPath = JsonPath.Prop(path, key);
        switch (key)
        {
            case "push": return ParsePush(v, keyPath, notes, out error);
            case "retract": return ParseRetract(v, keyPath, notes, out error);
            case "fall": return ParseFall(v, keyPath, out error);
            case "replace": return ParseReplace(v, keyPath, out error);
            case "area_replace": return ParseAreaReplace(v, keyPath, out error);
            case "craft": return ParseCraft(v, keyPath, out error);
            case "damage": return ParseDamage(v, keyPath, out error);
            case "restore_hunger": return ParseRestoreHunger(v, keyPath, out error);
            case "set_respawn": return ParseSetRespawn(v, keyPath, out error);
            case "stat": return ParseStatEffect(v, keyPath, out error);
            case "spread": return ParseSpread(v, keyPath, out error);
            default:
                if (!TryItemCount(v, keyPath, key, out var item, out var count, out error)) return null;
                return key == "take" ? new TakeEffect(item, count) : new GiveEffect(item, count);
        }
    }

    // stat の中身 {"id": 数値, "add": 0 でない整数}。id が定義されているかは Parse の最後に確かめる。
    private static StatEffect? ParseStatEffect(JsonElement v, string path, out string error)
    {
        error = "";
        if (v.ValueKind != JsonValueKind.Object) { error = JsonPath.Error(path, "stat がオブジェクトではありません"); return null; }
        if (JsonKeys.TryFindUnknown(v, StatAllowed, out var unknownKey))
        { error = JsonPath.Error(path, $"未知のキーです: {unknownKey}"); return null; }
        var idPath = JsonPath.Prop(path, "id");
        if (!v.TryGetProperty("id", out var idEl) || idEl.ValueKind != JsonValueKind.String || idEl.GetString() is not { Length: > 0 } stat)
        { error = JsonPath.Error(idPath, "id が無いか文字列ではありません"); return null; }
        if (!TryRangedInt(v, path, "add", -EffectLimits.MaxItemCount, EffectLimits.MaxItemCount, out var add, out error)) return null;
        if (add == 0) { error = JsonPath.Error(JsonPath.Prop(path, "add"), "0 は指定できません"); return null; }
        return new StatEffect(stat, add);
    }

    // 条件と作用が指す数値の名前
    private static IEnumerable<string> StatNames(Condition c) => c switch
    {
        StatBelowCondition sb => new[] { sb.Stat },
        AllCondition all => all.Items.SelectMany(StatNames),
        AnyCondition any => any.Items.SelectMany(StatNames),
        NotCondition not => StatNames(not.Inner),
        _ => Enumerable.Empty<string>(),
    };

    // craft の中身 {"station": ID}。station は必須。
    private static CraftEffect? ParseCraft(JsonElement v, string path, out string error)
    {
        error = "";
        if (v.ValueKind != JsonValueKind.Object) { error = JsonPath.Error(path, "craft がオブジェクトではありません"); return null; }
        if (JsonKeys.TryFindUnknown(v, CraftAllowed, out var unknownKey))
        { error = JsonPath.Error(path, $"未知のキーです: {unknownKey}"); return null; }
        var stationPath = JsonPath.Prop(path, "station");
        if (!v.TryGetProperty("station", out var stationEl) || stationEl.ValueKind != JsonValueKind.String)
        { error = JsonPath.Error(stationPath, "station が無いか文字列ではありません"); return null; }
        var station = stationEl.GetString()!;
        if (!NamespacedId.TryParse(station, out _)) { error = JsonPath.Error(stationPath, $"不正な ID です: {station}"); return null; }
        return new CraftEffect(station);
    }

    // damage の中身 {"amount": 1〜最大体力}。必須。
    private static DamageEffect? ParseDamage(JsonElement v, string path, out string error)
    {
        error = "";
        if (v.ValueKind != JsonValueKind.Object) { error = JsonPath.Error(path, "damage がオブジェクトではありません"); return null; }
        if (JsonKeys.TryFindUnknown(v, DamageAllowed, out var unknownKey))
        { error = JsonPath.Error(path, $"未知のキーです: {unknownKey}"); return null; }
        if (!TryRangedInt(v, path, "amount", 1, EffectLimits.MaxDamage, out var amount, out error)) return null;
        return new DamageEffect(amount);
    }

    // restore_hunger の中身 {"amount": 1〜最大空腹}。必須。
    private static RestoreHungerEffect? ParseRestoreHunger(JsonElement v, string path, out string error)
    {
        error = "";
        if (v.ValueKind != JsonValueKind.Object) { error = JsonPath.Error(path, "restore_hunger がオブジェクトではありません"); return null; }
        if (JsonKeys.TryFindUnknown(v, RestoreHungerAllowed, out var unknownKey))
        { error = JsonPath.Error(path, $"未知のキーです: {unknownKey}"); return null; }
        if (!TryRangedInt(v, path, "amount", 1, EffectLimits.MaxHunger, out var amount, out error)) return null;
        return new RestoreHungerEffect(amount);
    }

    // set_respawn の中身 {"up": 1〜最大の高さ}。up は必須。
    private static SetRespawnEffect? ParseSetRespawn(JsonElement v, string path, out string error)
    {
        error = "";
        if (v.ValueKind != JsonValueKind.Object) { error = JsonPath.Error(path, "set_respawn がオブジェクトではありません"); return null; }
        if (JsonKeys.TryFindUnknown(v, SetRespawnAllowed, out var unknownKey))
        { error = JsonPath.Error(path, $"未知のキーです: {unknownKey}"); return null; }
        if (!TryRangedInt(v, path, "up", 1, EffectLimits.MaxRespawnUp, out var up, out error)) return null;
        return new SetRespawnEffect(up);
    }

    // has / take / give の中身 {"item": ID, "count": 1〜9999}。どちらも必須。
    private static bool TryItemCount(JsonElement v, string path, string what, out string item, out int count, out string error)
    {
        item = "";
        count = 0;
        error = "";
        if (v.ValueKind != JsonValueKind.Object) { error = JsonPath.Error(path, $"{what} がオブジェクトではありません"); return false; }
        if (JsonKeys.TryFindUnknown(v, ItemCountAllowed, out var unknownKey))
        { error = JsonPath.Error(path, $"未知のキーです: {unknownKey}"); return false; }
        var itemPath = JsonPath.Prop(path, "item");
        if (!v.TryGetProperty("item", out var itemEl) || itemEl.ValueKind != JsonValueKind.String)
        { error = JsonPath.Error(itemPath, "item が無いか文字列ではありません"); return false; }
        item = itemEl.GetString()!;
        if (!NamespacedId.TryParse(item, out _)) { error = JsonPath.Error(itemPath, $"不正な ID です: {item}"); return false; }
        return TryRangedInt(v, path, "count", 1, EffectLimits.MaxItemCount, out count, out error);
    }

    private static PushEffect? ParsePush(JsonElement v, string path, List<string>? notes, out string error)
    {
        error = "";
        if (v.ValueKind != JsonValueKind.Object) { error = JsonPath.Error(path, "push がオブジェクトではありません"); return null; }
        if (JsonKeys.TryFindUnknown(v, PushAllowed, out var unknownKey))
        { error = JsonPath.Error(path, $"未知のキーです: {unknownKey}"); return null; }
        if (!TryEffectDir(v, path, out var dir, out error)) return null;
        if (!TryRangedInt(v, path, "limit", 1, EffectLimits.MaxPushLimit, out var limit, out error)) return null;
        NoteIfNull(v, "fill", path, notes);
        if (!TryBlockName(v, path, "fill", out var fill, out error)) return null;
        if (!TryRangedInt(v, path, "ticks", 1, EffectLimits.MaxTicks, out var ticks, out error)) return null;
        return new PushEffect(dir, limit, fill, ticks);
    }

    private static RetractEffect? ParseRetract(JsonElement v, string path, List<string>? notes, out string error)
    {
        error = "";
        if (v.ValueKind != JsonValueKind.Object) { error = JsonPath.Error(path, "retract がオブジェクトではありません"); return null; }
        if (JsonKeys.TryFindUnknown(v, RetractAllowed, out var unknownKey))
        { error = JsonPath.Error(path, $"未知のキーです: {unknownKey}"); return null; }
        if (!TryEffectDir(v, path, out var dir, out error)) return null;
        NoteIfNull(v, "clear", path, notes);
        NoteIfNull(v, "pull", path, notes);
        if (!TryBlockName(v, path, "clear", out var clear, out error)) return null;
        var pull = 0;
        if (v.TryGetProperty("pull", out var pullEl) && pullEl.ValueKind != JsonValueKind.Null)
        {
            if (pullEl.ValueKind != JsonValueKind.Number || !pullEl.TryGetInt32(out pull) || (pull != 0 && pull != 1))
            { error = JsonPath.Error(JsonPath.Prop(path, "pull"), "0 か 1 である必要があります"); return null; }
        }
        // clear も pull も無い retract は何も消さず、引きもしないので、黙って何もしないよう読み込み時に知らせる（#149）。
        // clear を省いて pull だけ使うのは正規の書き方なので警告しない。null の clear・pull は既に「省略と同じ」と警告しているので重ねない。
        if (clear is null && pull == 0 && !IsNullValue(v, "clear") && !IsNullValue(v, "pull"))
            notes?.Add(JsonPath.Error(path, "clear も pull も無いため retract は何もしません"));
        if (!TryRangedInt(v, path, "ticks", 1, EffectLimits.MaxTicks, out var ticks, out error)) return null;
        return new RetractEffect(dir, clear, pull, ticks);
    }

    // fall の中身 {"dir": 方向, "ticks": 1〜20}。向きの隣が空気なら 1 マス落ちる（重力）。
    private static FallEffect? ParseFall(JsonElement v, string path, out string error)
    {
        error = "";
        if (v.ValueKind != JsonValueKind.Object) { error = JsonPath.Error(path, "fall がオブジェクトではありません"); return null; }
        if (JsonKeys.TryFindUnknown(v, FallAllowed, out var unknownKey))
        { error = JsonPath.Error(path, $"未知のキーです: {unknownKey}"); return null; }
        if (!TryEffectDir(v, path, out var dir, out error)) return null;
        if (!TryRangedInt(v, path, "ticks", 1, EffectLimits.MaxTicks, out var ticks, out error)) return null;
        return new FallEffect(dir, ticks);
    }

    // replace の中身 {"block": ID}。block は必須。
    private static ReplaceEffect? ParseReplace(JsonElement v, string path, out string error)
    {
        error = "";
        if (v.ValueKind != JsonValueKind.Object) { error = JsonPath.Error(path, "replace がオブジェクトではありません"); return null; }
        if (JsonKeys.TryFindUnknown(v, ReplaceAllowed, out var unknownKey))
        { error = JsonPath.Error(path, $"未知のキーです: {unknownKey}"); return null; }
        var blockPath = JsonPath.Prop(path, "block");
        if (!v.TryGetProperty("block", out var blockEl) || blockEl.ValueKind != JsonValueKind.String)
        { error = JsonPath.Error(blockPath, "block が無いか文字列ではありません"); return null; }
        var block = blockEl.GetString()!;
        if (!NamespacedId.TryParse(block, out _)) { error = JsonPath.Error(blockPath, $"不正な ID です: {block}"); return null; }
        return new ReplaceEffect(block);
    }

    // spread の中身 {"dir": 方向, "into": [ID, ...]}。into は 1〜8 個の空でない配列で、どちらも必須。
    // 置くのはこのブロック自身の ID。into に無いブロック名は、読み込み時（ModLoader）に捨てる。
    private static SpreadEffect? ParseSpread(JsonElement v, string path, out string error)
    {
        error = "";
        if (v.ValueKind != JsonValueKind.Object) { error = JsonPath.Error(path, "spread がオブジェクトではありません"); return null; }
        if (JsonKeys.TryFindUnknown(v, SpreadAllowed, out var unknownKey))
        { error = JsonPath.Error(path, $"未知のキーです: {unknownKey}"); return null; }
        if (!TryEffectDir(v, path, out var dir, out error)) return null;
        var intoPath = JsonPath.Prop(path, "into");
        if (!v.TryGetProperty("into", out var intoEl) || intoEl.ValueKind != JsonValueKind.Array)
        { error = JsonPath.Error(intoPath, "into が無いか配列ではありません"); return null; }
        var count = intoEl.GetArrayLength();
        if (count < 1 || count > EffectLimits.MaxSpreadInto)
        { error = JsonPath.Error(intoPath, $"into は 1〜{EffectLimits.MaxSpreadInto} 個の配列である必要があります"); return null; }
        var into = new List<string>(count);
        var i = 0;
        foreach (var item in intoEl.EnumerateArray())
        {
            var itemPath = JsonPath.Index(intoPath, i++);
            if (item.ValueKind != JsonValueKind.String) { error = JsonPath.Error(itemPath, "into の要素が文字列ではありません"); return null; }
            var name = item.GetString()!;
            if (!NamespacedId.TryParse(name, out _)) { error = JsonPath.Error(itemPath, $"不正な ID です: {name}"); return null; }
            into.Add(name);
        }
        return new SpreadEffect(dir, into);
    }

    // area_replace の中身 {"radius": 1〜最大半径, "block": ID}。どちらも必須。空気は "base:air"（replace と同じ）。
    private static AreaReplaceEffect? ParseAreaReplace(JsonElement v, string path, out string error)
    {
        error = "";
        if (v.ValueKind != JsonValueKind.Object) { error = JsonPath.Error(path, "area_replace がオブジェクトではありません"); return null; }
        if (JsonKeys.TryFindUnknown(v, AreaReplaceAllowed, out var unknownKey))
        { error = JsonPath.Error(path, $"未知のキーです: {unknownKey}"); return null; }
        if (!TryRangedInt(v, path, "radius", 1, EffectLimits.MaxAreaRadius, out var radius, out error)) return null;
        var blockPath = JsonPath.Prop(path, "block");
        if (!v.TryGetProperty("block", out var blockEl) || blockEl.ValueKind != JsonValueKind.String)
        { error = JsonPath.Error(blockPath, "block が無いか文字列ではありません"); return null; }
        var block = blockEl.GetString()!;
        if (!NamespacedId.TryParse(block, out _)) { error = JsonPath.Error(blockPath, $"不正な ID です: {block}"); return null; }
        return new AreaReplaceEffect(radius, block);
    }

    private static bool TryEffectDir(JsonElement v, string path, out NeighborDir dir, out string error)
    {
        dir = default;
        error = "";
        var dirPath = JsonPath.Prop(path, "dir");
        if (!v.TryGetProperty("dir", out var dirEl) || dirEl.ValueKind != JsonValueKind.String)
        { error = JsonPath.Error(dirPath, "dir が無いか文字列ではありません"); return false; }
        var idx = Array.IndexOf(DirNames, dirEl.GetString());
        if (idx < 0)
        { error = JsonPath.Error(dirPath, $"不正な方向です: {dirEl.GetString()}"); return false; }
        dir = (NeighborDir)idx;
        return true;
    }

    private static bool TryRangedInt(JsonElement v, string path, string key, int min, int max, out int value, out string error)
    {
        value = 0;
        error = "";
        if (!v.TryGetProperty(key, out var el) || el.ValueKind != JsonValueKind.Number || !el.TryGetInt32(out value) || value < min || value > max)
        { error = JsonPath.Error(JsonPath.Prop(path, key), $"{min}〜{max} の整数である必要があります"); return false; }
        return true;
    }

    private static bool TryBlockName(JsonElement v, string path, string key, out string? name, out string error)
    {
        name = null;
        error = "";
        if (!v.TryGetProperty(key, out var el) || el.ValueKind == JsonValueKind.Null) return true;
        var keyPath = JsonPath.Prop(path, key);
        if (el.ValueKind != JsonValueKind.String) { error = JsonPath.Error(keyPath, $"{key} が文字列ではありません"); return false; }
        var s = el.GetString()!;
        if (!NamespacedId.TryParse(s, out _)) { error = JsonPath.Error(keyPath, $"不正な ID です: {s}"); return false; }
        name = s;
        return true;
    }

    private static readonly string[] ConditionKeys = { "timer", "signal_at_least", "player_interact", "player_on", "all", "any", "not", "neighbor", "chance", "has", "stat_below" };
    private static readonly string[] NeighborAllowed = { "dir", "block", "state" };
    private static readonly string[] ChanceAllowed = { "num", "den" };

    /// <summary>chance は {"num": N, "den": M} だけを受け付ける（1 ≤ M ≤ 1000000、0 ≤ N ≤ M）。</summary>
    private static Condition? ParseChance(JsonElement v, string path, out string error)
    {
        error = "";
        if (v.ValueKind != JsonValueKind.Object)
        { error = JsonPath.Error(path, "chance は {\"num\": N, \"den\": M} である必要があります"); return null; }
        if (JsonKeys.TryFindUnknown(v, ChanceAllowed, out var unknown))
        { error = JsonPath.Error(path, $"未知のキーです: {unknown}"); return null; }
        if (!v.TryGetProperty("den", out var d) || d.ValueKind != JsonValueKind.Number || !d.TryGetInt32(out var den) || den < 1 || den > EffectLimits.MaxChanceDen)
        { error = JsonPath.Error(JsonPath.Prop(path, "den"), $"den は 1 以上 {EffectLimits.MaxChanceDen} 以下の整数である必要があります"); return null; }
        if (!v.TryGetProperty("num", out var n) || n.ValueKind != JsonValueKind.Number || !n.TryGetInt32(out var num) || num < 0 || num > den)
        { error = JsonPath.Error(JsonPath.Prop(path, "num"), "num は 0 以上 den 以下の整数である必要があります"); return null; }
        return new ChanceCondition(num, den);
    }

    private static Condition? ParseCondition(JsonElement el, string path, int depth, List<string>? notes, out string error)
    {
        error = "";
        if (depth > MaxDepth) { error = JsonPath.Error(path, "条件の入れ子が深すぎます"); return null; }
        if (el.ValueKind != JsonValueKind.Object) { error = JsonPath.Error(path, "when がオブジェクトではありません"); return null; }

        if (JsonKeys.TryFindUnknown(el, ConditionKeys, out var unknownC))
        { error = JsonPath.Error(path, $"未知のキーです: {unknownC}"); return null; }

        string? key = null;
        foreach (var k in ConditionKeys)
        {
            // null のキーは「無い」として数える（Issue #60）
            if (!el.TryGetProperty(k, out var kv) || kv.ValueKind == JsonValueKind.Null)
            {
                NoteIfNull(el, k, path, notes);
                continue;
            }
            if (key is not null) { error = JsonPath.Error(path, $"条件のキーが複数あります: {key}, {k}"); return null; }
            key = k;
        }
        if (key is null) { error = JsonPath.Error(path, "条件のキーがありません"); return null; }
        var v = el.GetProperty(key);
        var keyPath = JsonPath.Prop(path, key);

        switch (key)
        {
            case "timer":
                // EffectLimits.MaxTimerTicks は条件 timer だけの上限。push / retract の ticks は MaxTicks を使う。
                if (v.ValueKind != JsonValueKind.Number || !v.TryGetInt32(out var ticks) || ticks < 1 || ticks > EffectLimits.MaxTimerTicks)
                { error = JsonPath.Error(keyPath, $"timer は 1 以上 {EffectLimits.MaxTimerTicks} 以下の整数である必要があります"); return null; }
                return new TimerCondition(ticks);
            case "signal_at_least":
                if (v.ValueKind != JsonValueKind.Number || !v.TryGetInt32(out var lvl) || lvl < 0 || lvl > 15)
                { error = JsonPath.Error(keyPath, "signal_at_least は 0〜15 の整数である必要があります"); return null; }
                return new SignalAtLeastCondition(lvl);
            case "chance":
                return ParseChance(v, keyPath, out error);
            case "player_interact":
                if (v.ValueKind != JsonValueKind.True) { error = JsonPath.Error(keyPath, "player_interact は true である必要があります"); return null; }
                return new PlayerInteractCondition();
            case "player_on":
                if (v.ValueKind != JsonValueKind.True) { error = JsonPath.Error(keyPath, "player_on は true である必要があります"); return null; }
                return new PlayerOnCondition();
            case "not":
            {
                if (v.ValueKind != JsonValueKind.Object)
                { error = JsonPath.Error(keyPath, "not は条件オブジェクト 1 つである必要があります"); return null; }
                var inner = ParseCondition(v, keyPath, depth + 1, notes, out error);
                return inner is null ? null : new NotCondition(inner);
            }
            case "has":
                return TryItemCount(v, keyPath, key, out var hasItem, out var hasCount, out error)
                    ? new HasItemCondition(hasItem, hasCount) : null;
            case "neighbor":
                return ParseNeighbor(v, keyPath, notes, out error);
            case "stat_below":
                return ParseStatBelow(v, keyPath, out error);
            default:
                if (v.ValueKind != JsonValueKind.Array || v.GetArrayLength() == 0)
                { error = JsonPath.Error(keyPath, $"{key} は空でない配列である必要があります"); return null; }
                var items = new List<Condition>();
                var i = 0;
                foreach (var item in v.EnumerateArray())
                {
                    var c = ParseCondition(item, JsonPath.Index(keyPath, i++), depth + 1, notes, out error);
                    if (c is null) return null;
                    items.Add(c);
                }
                return key == "all" ? new AllCondition(items) : new AnyCondition(items);
        }
    }

    // 任意キーの値が null のとき、省略と同じに扱ったうえで読み込みレポートに 1 件だけ残す（Issue #60）
    private static bool IsNullValue(JsonElement el, string key)
        => el.TryGetProperty(key, out var v) && v.ValueKind == JsonValueKind.Null;

    // 先頭の遷移が常に成り立つ状態どうしが輪になると、毎ティック入れ替わって on_enter も毎回走るので知らせる（#165）。
    // 自分へ戻るだけの遷移は、毎ティック作用を走らせる書き方として扱い、知らせない。
    private static void NoteAlwaysCycles(Dictionary<string, StateDefinition> states, List<string>? notes)
    {
        if (notes is null) return;
        var checkedStates = new HashSet<string>();
        foreach (var start in states.Keys)
        {
            var chain = new List<string>();
            var name = start;
            while (checkedStates.Add(name))
            {
                chain.Add(name);
                var transitions = states[name].Transitions;
                if (transitions.Count == 0 || !IsAlways(transitions[0].When)) break;
                name = transitions[0].To;
            }
            var at = chain.IndexOf(name);
            if (at < 0 || chain.Count - at < 2) continue;
            var last = chain[^1];
            if (states[last].Transitions.Count == 0 || states[last].Transitions[0].To != name) continue;
            notes.Add(JsonPath.Error(JsonPath.Prop("states", name),
                $"常に成り立つ遷移が輪になっていて、状態が毎ティック入れ替わります: {string.Join(" -> ", chain.Skip(at).Append(name))}"));
        }
    }

    private static bool IsAlways(Condition c) => c switch
    {
        SignalAtLeastCondition s => s.Level <= SignalCalculator.MinSignal,
        ChanceCondition ch => ch.Num >= ch.Den,
        AllCondition all => all.Items.All(IsAlways),
        AnyCondition any => any.Items.Any(IsAlways),
        _ => false,
    };

    internal static void NoteIfNull(JsonElement el, string key, string path, List<string>? notes)
    {
        if (notes is null || !el.TryGetProperty(key, out var v) || v.ValueKind != JsonValueKind.Null) return;
        notes.Add(JsonPath.Error(JsonPath.Prop(path, key), "null は省略と同じ扱いにします"));
    }

    private static readonly string[] DirNames = { "north", "east", "south", "west", "up", "down", "front", "back", "left", "right" };

    // stat_below の中身 {"<stat>": N}。stat は 1 つだけ指定する（定義されているかは Parse の最後に確かめる）。N は 0 以上の整数。
    private static StatBelowCondition? ParseStatBelow(JsonElement v, string path, out string error)
    {
        error = "";
        if (v.ValueKind != JsonValueKind.Object) { error = JsonPath.Error(path, "stat_below がオブジェクトではありません"); return null; }
        var props = v.EnumerateObject().ToList();
        if (props.Count != 1) { error = JsonPath.Error(path, "stat_below は stat 名を 1 つだけ持つオブジェクトである必要があります"); return null; }
        var stat = props[0].Name;
        var statPath = JsonPath.Prop(path, stat);
        if (props[0].Value.ValueKind != JsonValueKind.Number || !props[0].Value.TryGetInt32(out var value) || value < 0)
        { error = JsonPath.Error(statPath, "stat_below の値は 0 以上の整数である必要があります"); return null; }
        return new StatBelowCondition(stat, value);
    }

    private static NeighborCondition? ParseNeighbor(JsonElement v, string path, List<string>? notes, out string error)
    {
        error = "";
        if (v.ValueKind != JsonValueKind.Object) { error = JsonPath.Error(path, "neighbor はオブジェクトである必要があります"); return null; }
        if (JsonKeys.TryFindUnknown(v, NeighborAllowed, out var unknown))
        { error = JsonPath.Error(path, $"未知のキーです: {unknown}"); return null; }

        var dirPath = JsonPath.Prop(path, "dir");
        if (!v.TryGetProperty("dir", out var dirEl) || dirEl.ValueKind != JsonValueKind.String)
        { error = JsonPath.Error(dirPath, "dir が無いか文字列ではありません"); return null; }
        var dirIdx = Array.IndexOf(DirNames, dirEl.GetString());
        if (dirIdx < 0)
        { error = JsonPath.Error(dirPath, $"不正な方向です: {dirEl.GetString()}"); return null; }

        // 任意キーの null は省略と同じ扱い（Issue #60）
        NoteIfNull(v, "block", path, notes);
        NoteIfNull(v, "state", path, notes);
        string? block = null;
        if (v.TryGetProperty("block", out var blockEl) && blockEl.ValueKind != JsonValueKind.Null)
        {
            var blockPath = JsonPath.Prop(path, "block");
            if (blockEl.ValueKind != JsonValueKind.String)
            { error = JsonPath.Error(blockPath, "block が文字列ではありません"); return null; }
            block = blockEl.GetString();
            if (!NamespacedId.TryParse(block, out _))
            { error = JsonPath.Error(blockPath, $"不正な ID です: {block}"); return null; }
        }

        string? state = null;
        if (v.TryGetProperty("state", out var stateEl) && stateEl.ValueKind != JsonValueKind.Null)
        {
            var statePath = JsonPath.Prop(path, "state");
            if (stateEl.ValueKind != JsonValueKind.String)
            { error = JsonPath.Error(statePath, "state が文字列ではありません"); return null; }
            state = stateEl.GetString();
            if (string.IsNullOrEmpty(state))
            { error = JsonPath.Error(statePath, "state が空です"); return null; }
            if (System.Text.Encoding.UTF8.GetByteCount(state) > BehaviorDefinition.MaxStateNameBytes)
            { error = JsonPath.Error(statePath, $"state が長すぎます（UTF-8 で {BehaviorDefinition.MaxStateNameBytes} バイトまで）"); return null; }
        }

        if (block is null && state is null)
        { error = JsonPath.Error(path, "block と state のどちらかが必要です"); return null; }
        return new NeighborCondition((NeighborDir)dirIdx, block, state);
    }
}
