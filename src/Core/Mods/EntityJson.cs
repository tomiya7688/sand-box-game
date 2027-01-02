using System.Text.Json;

namespace SandBox.Core;

/// <summary>エンティティ定義 JSON の読み込みと検証。spawn.on と behavior は名前のまま返し、解決は後の段階で行う。</summary>
internal static class EntityJson
{
    private static readonly string[] Allowed = { "id", "health", "speed", "spawn", "behavior" };
    private static readonly string[] SpawnAllowed = { "on", "light", "limit" };
    private static readonly string[] LightAllowed = { "min", "max" };

    /// <summary>成功なら定義を返す。失敗なら null を返し、理由を error に入れる。</summary>
    public static EntityDefinition? Parse(string json, out string error, List<string>? notes = null)
    {
        error = "";
        try
        {
            using var doc = JsonDocument.Parse(json);
            // 入れ子の重複キーは後勝ちで黙って捨てられるので拒否する（ルートの重複は下で警告のみ・#132）
            var dupError = BehaviorJson.FindDuplicateKey(json, skipRoot: true);
            if (dupError is not null) { error = dupError; return null; }
            var root = doc.RootElement;
            if (root.ValueKind != JsonValueKind.Object) { error = "ルートがオブジェクトではありません"; return null; }
            if (JsonKeys.TryFindUnknown(root, Allowed, out var unknownKey))
            { error = $"未知のキーです: {unknownKey}"; return null; }
            if (JsonKeys.TryFindDuplicate(root, out var dupKey))
                notes?.Add($"キーが重複しています: {dupKey}（後の値を使います）");
            BehaviorJson.NoteIfNull(root, "spawn", "", notes);
            BehaviorJson.NoteIfNull(root, "behavior", "", notes);

            if (!root.TryGetProperty("id", out var idEl) || idEl.ValueKind != JsonValueKind.String)
            { error = "id が無いか文字列ではありません"; return null; }
            var id = idEl.GetString();
            if (!NamespacedId.TryParse(id, out _)) { error = $"不正な ID です: {id}"; return null; }

            if (!root.TryGetProperty("health", out var hpEl) || !TryInt(hpEl, out var health))
            { error = "health が無いか整数ではありません"; return null; }
            if (health < 1) { error = "health は 1 以上である必要があります"; return null; }

            if (!root.TryGetProperty("speed", out var spEl) || !TryNumber(spEl, out var speed))
            { error = "speed が無いか数値ではありません"; return null; }
            if (speed < 0) { error = "speed は 0 以上である必要があります"; return null; }

            EntitySpawn? spawn = null;
            if (root.TryGetProperty("spawn", out var spawnEl) && spawnEl.ValueKind != JsonValueKind.Null)
            {
                spawn = ParseSpawn(spawnEl, out error, notes);
                if (spawn is null) return null;
            }

            string? behavior = null;
            if (root.TryGetProperty("behavior", out var bhEl) && bhEl.ValueKind != JsonValueKind.Null)
            {
                if (bhEl.ValueKind != JsonValueKind.String) { error = "behavior が文字列ではありません"; return null; }
                behavior = bhEl.GetString();
                if (!NamespacedId.TryParse(behavior, out _)) { error = $"不正な behavior ID です: {behavior}"; return null; }
            }

            return new EntityDefinition(id!, health, speed, spawn, behavior);
        }
        // GetString は不正なサロゲートで InvalidOperationException を投げる
        catch (Exception ex) when (ex is JsonException or InvalidOperationException)
        {
            error = "JSON 不正: " + ex.Message;
            return null;
        }
    }

    private static EntitySpawn? ParseSpawn(JsonElement el, out string error, List<string>? notes)
    {
        error = "";
        if (el.ValueKind != JsonValueKind.Object) { error = "spawn がオブジェクトではありません"; return null; }
        if (JsonKeys.TryFindUnknown(el, SpawnAllowed, out var unknown))
        { error = $"未知のキーです: spawn.{unknown}"; return null; }
        BehaviorJson.NoteIfNull(el, "on", "spawn", notes);
        BehaviorJson.NoteIfNull(el, "light", "spawn", notes);
        BehaviorJson.NoteIfNull(el, "limit", "spawn", notes);

        string? on = null;
        if (el.TryGetProperty("on", out var onEl) && onEl.ValueKind != JsonValueKind.Null)
        {
            if (onEl.ValueKind != JsonValueKind.String) { error = "spawn.on が文字列ではありません"; return null; }
            on = onEl.GetString();
            if (!NamespacedId.TryParse(on, out _)) { error = $"不正な spawn.on の ID です: {on}"; return null; }
        }

        EntityLightRange? light = null;
        if (el.TryGetProperty("light", out var lightEl) && lightEl.ValueKind != JsonValueKind.Null)
        {
            light = ParseLight(lightEl, out error);
            if (light is null) return null;
        }

        int? limit = null;
        if (el.TryGetProperty("limit", out var limitEl) && limitEl.ValueKind != JsonValueKind.Null)
        {
            if (!TryInt(limitEl, out var lim)) { error = "spawn.limit が整数ではありません"; return null; }
            if (lim < 1) { error = "spawn.limit は 1 以上である必要があります"; return null; }
            limit = lim;
        }
        return new EntitySpawn(on, light, limit);
    }

    private static EntityLightRange? ParseLight(JsonElement el, out string error)
    {
        error = "";
        if (el.ValueKind != JsonValueKind.Object) { error = "spawn.light がオブジェクトではありません"; return null; }
        if (JsonKeys.TryFindUnknown(el, LightAllowed, out var unknown))
        { error = $"未知のキーです: spawn.light.{unknown}"; return null; }
        if (!el.TryGetProperty("min", out var minEl) || !TryInt(minEl, out var min))
        { error = "spawn.light.min が無いか整数ではありません"; return null; }
        if (!el.TryGetProperty("max", out var maxEl) || !TryInt(maxEl, out var max))
        { error = "spawn.light.max が無いか整数ではありません"; return null; }
        if (min < 0 || min > 15 || max < 0 || max > 15)
        { error = "spawn.light の min と max は 0〜15 である必要があります"; return null; }
        if (min > max)
        { error = "spawn.light の min は max 以下である必要があります"; return null; }
        return new EntityLightRange(min, max);
    }

    private static bool TryInt(JsonElement el, out int value)
    {
        value = 0;
        return el.ValueKind == JsonValueKind.Number && el.TryGetInt32(out value);
    }

    private static bool TryNumber(JsonElement el, out double value)
    {
        value = 0;
        return el.ValueKind == JsonValueKind.Number && el.TryGetDouble(out value);
    }
}
