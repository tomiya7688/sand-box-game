using System.Text.Json;
using System.Text.RegularExpressions;

namespace SandBox.Core;

/// <summary>
/// mods/&lt;ns&gt;/stats の JSON を数値の定義（<see cref="StatDefinition"/>）に変える。
/// 形: {"id", "label"?, "min", "max", "initial", "respawnAfter"?, "change"?: [{"every", "add", "when"?}]}。
/// 条件（when）は、数値の値だけで決まる形（stat_below・not・all・any・has・never）に限る。
/// </summary>
internal static class StatJson
{
    private static readonly string[] TopAllowed = { "id", "label", "min", "max", "initial", "respawnAfter", "change" };
    private static readonly string[] ChangeAllowed = { "every", "add", "when" };
    private static readonly Regex IdPattern = new("^[a-z][a-z0-9_]*$", RegexOptions.CultureInvariant);

    // 変化の周期と量の上限。周期は 1 以上 1,000,000 tick まで、1 回の量は絶対値 1000 まで。
    private const int MaxEvery = 1_000_000;
    private const int MaxAdd = 1000;

    /// <summary>JSON を読む。不正なら null を返し、error に理由を入れる。notes は読み込みの注意（ヌルの扱いなど）。</summary>
    public static StatDefinition? Parse(string json, out string error, List<string>? notes = null)
    {
        error = "";
        try
        {
            using var doc = JsonDocument.Parse(json);
            var root = doc.RootElement;
            if (root.ValueKind != JsonValueKind.Object) { error = "ルートがオブジェクトではありません"; return null; }
            if (JsonKeys.TryFindUnknown(root, TopAllowed, out var unknown))
            { error = $"未知のキーです: {unknown}"; return null; }

            if (!root.TryGetProperty("id", out var idEl) || idEl.ValueKind != JsonValueKind.String)
            { error = "id が無いか文字列ではありません"; return null; }
            var id = idEl.GetString()!;
            if (!IdPattern.IsMatch(id)) { error = $"不正な stat の ID です: {id}"; return null; }

            string? label = null;
            if (root.TryGetProperty("label", out var labelEl) && labelEl.ValueKind == JsonValueKind.String)
                label = labelEl.GetString();

            if (!TryInt(root, "min", "min", out var min, out error)) return null;
            if (!TryInt(root, "max", "max", out var max, out error)) return null;
            if (!TryInt(root, "initial", "initial", out var initial, out error)) return null;
            if (min >= max) { error = "min は max より小さい必要があります"; return null; }
            if (initial < min || initial > max) { error = "initial は min から max の範囲である必要があります"; return null; }

            int? respawnAfter = null;
            if (root.TryGetProperty("respawnAfter", out var respEl) && respEl.ValueKind != JsonValueKind.Null)
            {
                if (respEl.ValueKind != JsonValueKind.Number || !respEl.TryGetInt32(out var r) || r < 1)
                { error = "respawnAfter は 1 以上の整数である必要があります"; return null; }
                respawnAfter = r;
            }

            var changes = new List<StatChange>();
            if (root.TryGetProperty("change", out var changeEl) && changeEl.ValueKind != JsonValueKind.Null)
            {
                if (changeEl.ValueKind != JsonValueKind.Array) { error = "change は配列である必要があります"; return null; }
                foreach (var item in changeEl.EnumerateArray())
                {
                    var change = ParseChange(item, out error);
                    if (change is null) return null;
                    changes.Add(change);
                }
            }

            return new StatDefinition(id, label, min, max, initial, changes, respawnAfter);
        }
        catch (JsonException ex)
        {
            error = $"JSON が不正です: {ex.Message}";
            return null;
        }
    }

    private static StatChange? ParseChange(JsonElement el, out string error)
    {
        error = "";
        if (el.ValueKind != JsonValueKind.Object) { error = "change の要素がオブジェクトではありません"; return null; }
        if (JsonKeys.TryFindUnknown(el, ChangeAllowed, out var unknown))
        { error = $"change に未知のキーです: {unknown}"; return null; }

        if (!TryInt(el, "every", "change.every", out var every, out error)) return null;
        if (every < 1 || every > MaxEvery) { error = $"change.every は 1 以上 {MaxEvery} 以下の整数である必要があります"; return null; }
        if (!TryInt(el, "add", "change.add", out var add, out error)) return null;
        if (add == 0 || Math.Abs(add) > MaxAdd) { error = $"change.add は 0 以外で絶対値 {MaxAdd} 以下の整数である必要があります"; return null; }

        Condition? when = null;
        if (el.TryGetProperty("when", out var whenEl) && whenEl.ValueKind != JsonValueKind.Null)
        {
            when = BehaviorJson.ParseConditionAt(whenEl, "change.when", null, out error);
            if (when is null) return null;
            if (!IsStatCondition(when)) { error = "change.when は stat_below・not・all・any・has・never だけ使えます"; return null; }
        }

        return new StatChange(every, add, when);
    }

    private static bool TryInt(JsonElement obj, string name, string path, out int value, out string error)
    {
        error = "";
        value = 0;
        if (!obj.TryGetProperty(name, out var el) || el.ValueKind != JsonValueKind.Number || !el.TryGetInt32(out value))
        {
            error = $"{path} は整数である必要があります";
            return false;
        }
        return true;
    }

    // 数値だけで決まる条件か。プレイヤーの数値・持ち物で判定できるものに限る。
    private static bool IsStatCondition(Condition c) => c switch
    {
        StatBelowCondition or HasItemCondition or NeverCondition => true,
        NotCondition n => IsStatCondition(n.Inner),
        AllCondition all => all.Items.All(IsStatCondition),
        AnyCondition any => any.Items.All(IsStatCondition),
        _ => false,
    };

    /// <summary>条件に現れる stat 名をすべて集める（未知の stat の検査に使う）。</summary>
    public static void CollectStatNames(Condition c, List<string> into)
    {
        switch (c)
        {
            case StatBelowCondition sb: into.Add(sb.Stat); break;
            case NotCondition n: CollectStatNames(n.Inner, into); break;
            case AllCondition all: foreach (var i in all.Items) CollectStatNames(i, into); break;
            case AnyCondition any: foreach (var i in any.Items) CollectStatNames(i, into); break;
        }
    }
}
