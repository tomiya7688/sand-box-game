using System.Text.Json;

namespace SandBox.Core;

/// <summary>アイテム定義 JSON の読み込みと検証。places_block は名前のまま返し、解決は呼び出し側が行う。</summary>
internal static class ItemJson
{
    private static readonly string[] Allowed = { "id", "places_block" };

    public readonly record struct Raw(string Id, string? PlacesBlock);

    public static Raw? Parse(string json, out string error, List<string>? notes = null)
    {
        error = "";
        try
        {
            using var doc = JsonDocument.Parse(json);
            var root = doc.RootElement;
            if (root.ValueKind != JsonValueKind.Object) { error = "ルートがオブジェクトではありません"; return null; }
            if (JsonKeys.TryFindUnknown(root, Allowed, out var unknownKey))
            { error = $"未知のキーです: {unknownKey}（使えるキー: {string.Join(", ", Allowed)}）"; return null; }
            // 重複したキーは後勝ちで黙って片方が消えるので拒否する（Issue #163。ShapeJson と同じ扱い）
            if (JsonKeys.TryFindDuplicate(root, out var dupKey))
            { error = $"キーが重複しています: {dupKey}（1 つだけ書いてください）"; return null; }

            if (!root.TryGetProperty("id", out var idEl) || idEl.ValueKind != JsonValueKind.String)
            { error = "id が無いか文字列ではありません"; return null; }
            var id = idEl.GetString();
            if (!NamespacedId.TryParse(id, out _)) { error = $"不正な ID です: {id}"; return null; }

            string? places = null;
            // null は未指定として扱い、警告を 1 件残す（Issue #60）
            BehaviorJson.NoteIfNull(root, "places_block", "", notes);
            if (root.TryGetProperty("places_block", out var pEl) && pEl.ValueKind != JsonValueKind.Null)
            {
                if (pEl.ValueKind != JsonValueKind.String) { error = "places_block が文字列ではありません"; return null; }
                places = pEl.GetString();
                if (!NamespacedId.TryParse(places, out _)) { error = $"places_block の ID が不正です: {places}"; return null; }
            }
            return new Raw(id!, places);
        }
        // GetString は不正なサロゲートで InvalidOperationException を投げる
        catch (Exception ex) when (ex is JsonException or InvalidOperationException)
        {
            error = "JSON 不正: " + ex.Message;
            return null;
        }
    }
}
