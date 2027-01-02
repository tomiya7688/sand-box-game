using System.Text.Json;

namespace SandBox.Core;

/// <summary>
/// 数値（stat）の定義 JSON の読み込みと検証（Issue #310）。
/// <c>{"id", "label"?, "min"?, "max", "initial"?, "change"?: [{"every", "add", "when"?}], "at_min"?: {"respawn": {"after"}}}</c>。
/// min の省略は 0、initial の省略は max。when は stat / all / any / not。
/// </summary>
internal static class StatJson
{
    /// <summary>値の上限（min・max・add の絶対値）。アイテムの個数の上限と同じ。</summary>
    private const int MaxValue = EffectLimits.MaxItemCount;

    private static readonly string[] Allowed = { "id", "label", "min", "max", "initial", "change", "at_min" };
    private static readonly string[] ChangeAllowed = { "every", "add", "when" };
    private static readonly string[] AtMinAllowed = { "respawn" };
    private static readonly string[] RespawnAllowed = { "after" };
    private static readonly string[] WhenAllowed = { "stat", "all", "any", "not" };
    private static readonly string[] StatAllowed = { "id", "at_least", "at_most" };

    public static StatDefinition? Parse(string json, out string error)
    {
        try
        {
            using var doc = JsonDocument.Parse(json);
            var root = doc.RootElement;
            Check(root, "", Allowed);

            var id = Text(root, "", "id");
            if (!NamespacedId.TryParse(id, out _)) throw Fail("id", $"不正な ID です: {id}");
            var label = root.TryGetProperty("label", out _) ? Text(root, "", "label") : null;
            var min = root.TryGetProperty("min", out _) ? Int(root, "", "min", 0, MaxValue) : 0;
            var max = Int(root, "", "max", 0, MaxValue);
            if (min >= max) throw Fail("max", "max は min より大きくしてください");
            var initial = root.TryGetProperty("initial", out _) ? Int(root, "", "initial", min, max) : max;

            var changes = new List<StatChange>();
            if (root.TryGetProperty("change", out var list))
            {
                if (list.ValueKind != JsonValueKind.Array) throw Fail("change", "配列ではありません");
                foreach (var el in list.EnumerateArray())
                {
                    var path = JsonPath.Index("change", changes.Count);
                    Check(el, path, ChangeAllowed);
                    var every = Int(el, path, "every", 1, EffectLimits.MaxTimerTicks);
                    var add = Int(el, path, "add", -MaxValue, MaxValue);
                    if (add == 0) throw Fail(JsonPath.Prop(path, "add"), "0 は指定できません");
                    var when = el.TryGetProperty("when", out var w) ? Condition(w, JsonPath.Prop(path, "when")) : null;
                    changes.Add(new StatChange(every, add, when));
                }
            }

            int? respawnAfter = null;
            if (root.TryGetProperty("at_min", out var atMin))
            {
                Check(atMin, "at_min", AtMinAllowed);
                if (!atMin.TryGetProperty("respawn", out var respawn)) throw Fail("at_min", "respawn が必要です");
                Check(respawn, "at_min.respawn", RespawnAllowed);
                respawnAfter = Int(respawn, "at_min.respawn", "after", 1, EffectLimits.MaxTimerTicks);
            }

            error = "";
            return new StatDefinition(id, label, min, max, initial, changes, respawnAfter);
        }
        // GetString は不正なサロゲートで InvalidOperationException を投げる
        catch (Exception ex) when (ex is JsonException or InvalidOperationException)
        {
            error = "JSON 不正: " + ex.Message;
            return null;
        }
        catch (FormatException ex)
        {
            error = ex.Message;
            return null;
        }
    }

    private static Condition Condition(JsonElement el, string path)
    {
        Check(el, path, WhenAllowed);
        var props = el.EnumerateObject().ToList();
        if (props.Count != 1) throw Fail(path, "stat / all / any / not のどれか 1 つだけを指定してください");
        var key = props[0].Name;
        var value = props[0].Value;
        var keyPath = JsonPath.Prop(path, key);
        switch (key)
        {
            case "not":
                return new NotCondition(Condition(value, keyPath));
            case "all":
            case "any":
                if (value.ValueKind != JsonValueKind.Array || value.GetArrayLength() == 0)
                    throw Fail(keyPath, "空でない配列である必要があります");
                var items = value.EnumerateArray().Select((c, i) => Condition(c, JsonPath.Index(keyPath, i))).ToList();
                return key == "all" ? new AllCondition(items) : new AnyCondition(items);
            default:
                Check(value, keyPath, StatAllowed);
                var stat = Text(value, keyPath, "id");
                int? atLeast = value.TryGetProperty("at_least", out _) ? Int(value, keyPath, "at_least", 0, MaxValue) : null;
                int? atMost = value.TryGetProperty("at_most", out _) ? Int(value, keyPath, "at_most", 0, MaxValue) : null;
                if (atLeast is null && atMost is null) throw Fail(keyPath, "at_least か at_most が必要です");
                return new StatCondition(stat, atLeast, atMost);
        }
    }

    private static FormatException Fail(string path, string message) => new(JsonPath.Error(path, message));

    // オブジェクトで、未知のキーと重複したキーが無いことを確かめる
    private static void Check(JsonElement el, string path, string[] allowed)
    {
        if (el.ValueKind != JsonValueKind.Object) throw Fail(path, "オブジェクトではありません");
        if (JsonKeys.TryFindUnknown(el, allowed, out var unknown)) throw Fail(path, $"未知のキーです: {unknown}");
        if (JsonKeys.TryFindDuplicate(el, out var dup)) throw Fail(path, $"キーが重複しています: {dup}（1 つだけ書いてください）");
    }

    private static string Text(JsonElement el, string path, string key)
    {
        if (!el.TryGetProperty(key, out var v) || v.ValueKind != JsonValueKind.String)
            throw Fail(JsonPath.Prop(path, key), "無いか文字列ではありません");
        return v.GetString()!;
    }

    private static int Int(JsonElement el, string path, string key, int min, int max)
    {
        if (!el.TryGetProperty(key, out var v) || v.ValueKind != JsonValueKind.Number || !v.TryGetInt32(out var n) || n < min || n > max)
            throw Fail(JsonPath.Prop(path, key), $"{min}〜{max} の整数が必要です");
        return n;
    }
}
