using System.Text.Json;

namespace SandBox.Core;

/// <summary>ブロック定義の random_tick の読み込みと検証。</summary>
internal static class RandomTickJson
{
    /// <summary>支えを探す距離と、広がる範囲・試行回数の上限（1 回の処理の費用を抑える）。</summary>
    public const int MaxDistance = 8, MaxRange = 4, MaxAttempts = 8;

    /// <summary>成功なら規則の一覧を返す。失敗なら null を返し、理由を error に入れる。</summary>
    public static IReadOnlyList<RandomTickRule>? Parse(JsonElement el, out string error)
    {
        error = "";
        if (el.ValueKind != JsonValueKind.Array) { error = "random_tick が配列ではありません"; return null; }
        var rules = new List<RandomTickRule>();
        foreach (var item in el.EnumerateArray())
        {
            string path = JsonPath.Index("random_tick", rules.Count);
            var rule = ParseRule(item, path, out error);
            if (rule is null) return null;
            rules.Add(rule);
        }
        return rules;
    }

    private static RandomTickRule? ParseRule(JsonElement el, string path, out string error)
    {
        if (!CheckObject(el, path, out error, "when", "replace", "spread")) return null;
        bool? covered = null;
        DisconnectedCondition? disconnected = null;
        if (el.TryGetProperty("when", out var when))
        {
            var wp = path + ".when";
            if (!CheckObject(when, wp, out error, "covered", "disconnected")) return null;
            if (!TryBool(when, "covered", wp, out covered, out error)) return null;
            if (when.TryGetProperty("disconnected", out var dc))
            {
                var dp = wp + ".disconnected";
                if (!CheckObject(dc, dp, out error, "from", "through", "distance")) return null;
                var from = Names(dc, "from", dp, out error);
                if (from is null) return null;
                IReadOnlyList<string>? through = null;
                if (dc.TryGetProperty("through", out _) && (through = Names(dc, "through", dp, out error)) is null) return null;
                if (!TryInt(dc, "distance", dp, 1, MaxDistance, null, out var distance, out error)) return null;
                disconnected = new DisconnectedCondition(from, through, distance);
            }
        }

        string? replace = null;
        SpreadRule? spread = null;
        if (el.TryGetProperty("replace", out var rp) && !TryName(rp, path + ".replace", out replace, out error)) return null;
        if (el.TryGetProperty("spread", out var sp))
        {
            var p = path + ".spread";
            if (!CheckObject(sp, p, out error, "block", "horizontal", "up", "down", "attempts", "when")) return null;
            if (!sp.TryGetProperty("block", out var blockEl)) { error = $"{p}: block がありません"; return null; }
            if (!TryName(blockEl, p + ".block", out var block, out error)) return null;
            if (!TryInt(sp, "horizontal", p, 0, MaxRange, 1, out var h, out error)) return null;
            if (!TryInt(sp, "up", p, 0, MaxRange, 1, out var up, out error)) return null;
            if (!TryInt(sp, "down", p, 0, MaxRange, 1, out var down, out error)) return null;
            if (!TryInt(sp, "attempts", p, 1, MaxAttempts, 1, out var attempts, out error)) return null;
            bool? targetCovered = null;
            if (sp.TryGetProperty("when", out var tw))
            {
                if (!CheckObject(tw, p + ".when", out error, "covered")) return null;
                if (!TryBool(tw, "covered", p + ".when", out targetCovered, out error)) return null;
            }
            spread = new SpreadRule(block!, h, up, down, attempts, targetCovered);
        }
        if ((replace is null) == (spread is null)) { error = $"{path}: replace か spread のどちらか一方を指定してください"; return null; }
        return new RandomTickRule(covered, disconnected, replace, spread);
    }

    private static bool CheckObject(JsonElement el, string path, out string error, params string[] allowed)
    {
        error = "";
        if (el.ValueKind != JsonValueKind.Object) error = $"{path} がオブジェクトではありません";
        else if (JsonKeys.TryFindUnknown(el, allowed, out var unknown)) error = $"{path}: 未知のキーです: {unknown}";
        else if (JsonKeys.TryFindDuplicate(el, out var dup)) error = $"{path}: キーが重複しています: {dup}";
        return error.Length == 0;
    }

    private static bool TryName(JsonElement el, string path, out string? name, out string error)
    {
        error = "";
        name = el.ValueKind == JsonValueKind.String ? el.GetString() : null;
        if (name is not null && NamespacedId.TryParse(name, out _)) return true;
        error = $"{path} がブロック ID ではありません";
        return false;
    }

    private static List<string>? Names(JsonElement obj, string key, string path, out string error)
    {
        error = $"{path}.{key} はブロック ID の配列（1 個以上）である必要があります";
        if (!obj.TryGetProperty(key, out var el) || el.ValueKind != JsonValueKind.Array || el.GetArrayLength() == 0) return null;
        var names = new List<string>();
        foreach (var e in el.EnumerateArray())
        {
            if (!TryName(e, $"{path}.{key}", out var name, out error)) return null;
            names.Add(name!);
        }
        error = "";
        return names;
    }

    private static bool TryBool(JsonElement obj, string key, string path, out bool? value, out string error)
    {
        value = null;
        error = "";
        if (!obj.TryGetProperty(key, out var el)) return true;
        if (el.ValueKind is JsonValueKind.True or JsonValueKind.False) { value = el.GetBoolean(); return true; }
        error = $"{path}.{key} が真偽値ではありません";
        return false;
    }

    private static bool TryInt(JsonElement obj, string key, string path, int min, int max, int? fallback, out int value, out string error)
    {
        error = "";
        value = fallback ?? 0;
        if (!obj.TryGetProperty(key, out var el)) { if (fallback is not null) return true; }
        else if (el.ValueKind == JsonValueKind.Number && el.TryGetInt32(out value) && value >= min && value <= max) return true;
        error = $"{path}.{key} は {min}〜{max} の整数である必要があります";
        return false;
    }
}
