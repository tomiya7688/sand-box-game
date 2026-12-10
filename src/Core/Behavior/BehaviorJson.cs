using System.Text.Json;

namespace SandBox.Core;

/// <summary>行動定義 JSON の読込と検証。未知のキーを含め、違反は定義ごと捨てる。</summary>
internal static class BehaviorJson
{
    private const int MaxDepth = 16;
    private static readonly string[] Allowed = { "id", "initial", "states" };
    private static readonly string[] StateAllowed = { "animation", "signal", "transitions" };
    private static readonly string[] TransitionAllowed = { "to", "when" };

    public static BehaviorDefinition? Parse(string json, out string error)
    {
        error = "";
        try
        {
            using var doc = JsonDocument.Parse(json);
            var root = doc.RootElement;
            if (root.ValueKind != JsonValueKind.Object) { error = "ルートがオブジェクトではありません"; return null; }
            if (JsonKeys.TryFindUnknown(root, Allowed, out var unknownKey))
            { error = $"未知のキーです: {unknownKey}"; return null; }

            if (!root.TryGetProperty("id", out var idEl) || idEl.ValueKind != JsonValueKind.String)
            { error = "id が無いか文字列ではありません"; return null; }
            var id = idEl.GetString();
            if (!NamespacedId.TryParse(id, out _)) { error = $"不正な ID です: {id}"; return null; }

            if (!root.TryGetProperty("initial", out var initEl) || initEl.ValueKind != JsonValueKind.String)
            { error = "initial が無いか文字列ではありません"; return null; }
            var initial = initEl.GetString()!;

            if (!root.TryGetProperty("states", out var statesEl) || statesEl.ValueKind != JsonValueKind.Object)
            { error = "states が無いかオブジェクトではありません"; return null; }

            var states = new Dictionary<string, StateDefinition>();
            foreach (var prop in statesEl.EnumerateObject())
            {
                if (prop.Name.Length == 0) { error = "状態名が空です"; return null; }
                if (System.Text.Encoding.UTF8.GetByteCount(prop.Name) > BehaviorDefinition.MaxStateNameBytes)
                { error = $"状態名が長すぎます（UTF-8 で {BehaviorDefinition.MaxStateNameBytes} バイトまで）"; return null; }
                var st = ParseState(prop.Value, prop.Name, out error);
                if (st is null) return null;
                states[prop.Name] = st;
            }
            if (states.Count == 0) { error = "states が空です"; return null; }
            if (!states.ContainsKey(initial)) { error = $"initial が存在しない状態を指しています: {initial}"; return null; }
            foreach (var (name, st) in states)
                foreach (var t in st.Transitions)
                    if (!states.ContainsKey(t.To))
                    { error = $"状態 {name} の遷移先が存在しません: {t.To}"; return null; }

            return new BehaviorDefinition(id!, initial, states);
        }
        // GetString は不正なサロゲートで InvalidOperationException を投げる
        catch (Exception ex) when (ex is JsonException or InvalidOperationException)
        {
            error = "JSON 不正: " + ex.Message;
            return null;
        }
    }

    private static StateDefinition? ParseState(JsonElement el, string name, out string error)
    {
        error = "";
        if (el.ValueKind != JsonValueKind.Object) { error = $"状態 {name} がオブジェクトではありません"; return null; }

        if (JsonKeys.TryFindUnknown(el, StateAllowed, out var unknownKey))
        { error = $"状態 {name} に未知のキーがあります: {unknownKey}"; return null; }

        string? animation = null;
        if (el.TryGetProperty("animation", out var animEl) && animEl.ValueKind != JsonValueKind.Null)
        {
            if (animEl.ValueKind != JsonValueKind.String) { error = $"状態 {name} の animation が文字列ではありません"; return null; }
            animation = animEl.GetString();
        }

        int? signal = null;
        if (el.TryGetProperty("signal", out var sigEl) && sigEl.ValueKind != JsonValueKind.Null)
        {
            if (sigEl.ValueKind != JsonValueKind.Number || !sigEl.TryGetInt32(out var s) || s < 0 || s > 15)
            { error = $"状態 {name} の signal は 0〜15 の整数である必要があります"; return null; }
            signal = s;
        }

        var transitions = new List<Transition>();
        if (el.TryGetProperty("transitions", out var trEl))
        {
            if (trEl.ValueKind != JsonValueKind.Array) { error = $"状態 {name} の transitions が配列ではありません"; return null; }
            foreach (var t in trEl.EnumerateArray())
            {
                if (t.ValueKind != JsonValueKind.Object) { error = $"状態 {name} の遷移がオブジェクトではありません"; return null; }
                if (JsonKeys.TryFindUnknown(t, TransitionAllowed, out var unknownT))
                { error = $"状態 {name} の遷移に未知のキーがあります: {unknownT}"; return null; }
                if (!t.TryGetProperty("to", out var toEl) || toEl.ValueKind != JsonValueKind.String)
                { error = $"状態 {name} の遷移に to がありません"; return null; }
                if (!t.TryGetProperty("when", out var whenEl))
                { error = $"状態 {name} の遷移に when がありません"; return null; }
                var cond = ParseCondition(whenEl, 0, out error);
                if (cond is null) return null;
                transitions.Add(new Transition(cond, toEl.GetString()!));
            }
        }
        return new StateDefinition(animation, signal, transitions);
    }

    private static readonly string[] ConditionKeys = { "timer", "signal_at_least", "player_interact", "all", "any" };

    private static Condition? ParseCondition(JsonElement el, int depth, out string error)
    {
        error = "";
        if (depth > MaxDepth) { error = "条件の入れ子が深すぎます"; return null; }
        if (el.ValueKind != JsonValueKind.Object) { error = "when がオブジェクトではありません"; return null; }

        if (JsonKeys.TryFindUnknown(el, ConditionKeys, out var unknownC))
        { error = $"条件に未知のキーがあります: {unknownC}"; return null; }

        string? key = null;
        foreach (var k in ConditionKeys)
        {
            if (!el.TryGetProperty(k, out _)) continue;
            if (key is not null) { error = $"条件のキーが複数あります: {key}, {k}"; return null; }
            key = k;
        }
        if (key is null) { error = "条件のキーがありません"; return null; }
        var v = el.GetProperty(key);

        switch (key)
        {
            case "timer":
                if (v.ValueKind != JsonValueKind.Number || !v.TryGetInt32(out var ticks) || ticks < 1)
                { error = "timer は 1 以上の整数である必要があります"; return null; }
                return new TimerCondition(ticks);
            case "signal_at_least":
                if (v.ValueKind != JsonValueKind.Number || !v.TryGetInt32(out var lvl) || lvl < 0 || lvl > 15)
                { error = "signal_at_least は 0〜15 の整数である必要があります"; return null; }
                return new SignalAtLeastCondition(lvl);
            case "player_interact":
                if (v.ValueKind != JsonValueKind.True) { error = "player_interact は true である必要があります"; return null; }
                return new PlayerInteractCondition();
            default:
                if (v.ValueKind != JsonValueKind.Array || v.GetArrayLength() == 0)
                { error = $"{key} は空でない配列である必要があります"; return null; }
                var items = new List<Condition>();
                foreach (var item in v.EnumerateArray())
                {
                    var c = ParseCondition(item, depth + 1, out error);
                    if (c is null) return null;
                    items.Add(c);
                }
                return key == "all" ? new AllCondition(items) : new AnyCondition(items);
        }
    }
}
