using System.Text.Json;

namespace SandBox.Core;

/// <summary>バイオーム定義 JSON の読込と検証（BlockJson と同じ扱い: 未知のキーや不正な値は定義ごと拒否する）。</summary>
internal static class BiomeJson
{
    private static readonly string[] Allowed = { "temperature", "humidity", "base_height", "amplitude", "top", "filler", "filler_depth", "plants" };
    private static readonly string[] Required = { "temperature", "humidity", "base_height", "top", "filler" };

    // 地表は 1〜Chunk.Height - 2 に置くので、それを超える値は指定どおりに生成できない
    private const int MaxTerrain = Chunk.Height - 2;

    // 範囲外の値の代わりに使う値。mods/base/biomes/plains.json と同じ
    private const int DefaultBaseHeight = 64, DefaultAmplitude = 8, DefaultFillerDepth = 3;

    /// <summary>成功なら定義を返す。失敗なら null を返し、理由を error に入れる。id はファイル名から作った "ns:stem"。</summary>
    public static BiomeDefinition? Parse(string json, string id, out string error, List<string>? notes = null)
    {
        error = "";
        try
        {
            using var doc = JsonDocument.Parse(json);
            var root = doc.RootElement;
            if (root.ValueKind != JsonValueKind.Object) { error = "ルートがオブジェクトではありません"; return null; }
            if (JsonKeys.TryFindUnknown(root, Allowed, out var unknownKey))
            { error = $"未知のキーです: {unknownKey}"; return null; }
            if (JsonKeys.TryFindDuplicate(root, out var dupKey))
                notes?.Add($"キーが重複しています: {dupKey}（後の値を使います）");

            // 任意キーの null は省略と同じ扱いにして、警告を 1 件残す
            foreach (var key in Allowed) BehaviorJson.NoteIfNull(root, key, "", notes);

            foreach (var key in Required)
            {
                if (!root.TryGetProperty(key, out var el) || el.ValueKind == JsonValueKind.Null)
                { error = $"必須のキーがありません: {key}"; return null; }
            }

            if (!TryNumber(root, "temperature", -1, 1, out var temperature, out error)) return null;
            if (!TryNumber(root, "humidity", -1, 1, out var humidity, out error)) return null;
            if (!TryInt(root, "base_height", out var baseHeight, out error)) return null;
            var amplitude = 0;
            if (Present(root, "amplitude") && !TryInt(root, "amplitude", out amplitude, out error)) return null;
            if (!TryId(root, "top", out var top, out error)) return null;
            if (!TryId(root, "filler", out var filler, out error)) return null;
            var fillerDepth = 0;
            if (Present(root, "filler_depth"))
            {
                if (!TryInt(root, "filler_depth", out fillerDepth, out error)) return null;
                if (fillerDepth < 0) { error = "filler_depth は 0 以上の整数である必要があります"; return null; }
            }

            baseHeight = InRange("base_height", baseHeight, 1, DefaultBaseHeight, notes);
            if (Present(root, "amplitude")) amplitude = InRange("amplitude", amplitude, 0, DefaultAmplitude, notes);
            fillerDepth = InRange("filler_depth", fillerDepth, 0, DefaultFillerDepth, notes);

            var plants = new List<string>();
            if (Present(root, "plants"))
            {
                var pl = root.GetProperty("plants");
                if (pl.ValueKind != JsonValueKind.Array) { error = "plants が配列ではありません"; return null; }
                foreach (var e in pl.EnumerateArray())
                {
                    if (e.ValueKind != JsonValueKind.String) { error = "plants の要素が文字列ではありません"; return null; }
                    var plant = e.GetString();
                    if (!NamespacedId.TryParse(plant, out _)) { error = $"plants の ID が不正です: {plant}"; return null; }
                    plants.Add(plant!);
                }
            }

            return new BiomeDefinition(id, temperature, humidity, baseHeight, amplitude, top, filler, fillerDepth, plants);
        }
        // GetString は不正なサロゲートで InvalidOperationException を投げる
        catch (Exception ex) when (ex is JsonException or InvalidOperationException)
        {
            error = "JSON 不正: " + ex.Message;
            return null;
        }
    }

    private static int InRange(string key, int value, int min, int fallback, List<string>? notes)
    {
        if (value >= min && value <= MaxTerrain) return value;
        notes?.Add($"{key} は {min} 以上 {MaxTerrain} 以下である必要があります: {value}（{fallback} を使います）");
        return fallback;
    }

    // null と無いキーは同じ扱い（任意キーの省略）
    internal static bool Present(JsonElement root, string key) =>
        root.TryGetProperty(key, out var el) && el.ValueKind != JsonValueKind.Null;

    internal static bool TryNumber(JsonElement root, string key, double min, double max, out double value, out string error)
    {
        error = "";
        value = 0;
        var el = root.GetProperty(key);
        if (el.ValueKind != JsonValueKind.Number) { error = $"{key} が数値ではありません"; return false; }
        value = el.GetDouble();
        if (value < min || value > max) { error = $"{key} は {min} 以上 {max} 以下である必要があります: {value}"; return false; }
        return true;
    }

    internal static bool TryInt(JsonElement root, string key, out int value, out string error)
    {
        error = "";
        var el = root.GetProperty(key);
        if (el.ValueKind != JsonValueKind.Number || !el.TryGetInt32(out value))
        { value = 0; error = $"{key} が整数ではありません"; return false; }
        return true;
    }

    internal static bool TryId(JsonElement root, string key, out string value, out string error)
    {
        error = "";
        value = "";
        var el = root.GetProperty(key);
        if (el.ValueKind != JsonValueKind.String) { error = $"{key} が文字列ではありません"; return false; }
        var s = el.GetString();
        if (!NamespacedId.TryParse(s, out _)) { error = $"{key} の ID が不正です: {s}"; return false; }
        value = s!;
        return true;
    }
}
