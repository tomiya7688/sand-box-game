using System.Text.Json;

namespace SandBox.Core;

/// <summary>アイテム定義 JSON の読込と検証。places_block は名前のまま返し、解決は呼び出し側が行う。</summary>
internal static class ItemJson
{
    public readonly record struct Raw(string Id, string? PlacesBlock);

    public static Raw? Parse(string json, out string error)
    {
        error = "";
        try
        {
            using var doc = JsonDocument.Parse(json);
            var root = doc.RootElement;
            if (root.ValueKind != JsonValueKind.Object) { error = "ルートがオブジェクトではありません"; return null; }

            if (!root.TryGetProperty("id", out var idEl) || idEl.ValueKind != JsonValueKind.String)
            { error = "id が無いか文字列ではありません"; return null; }
            var id = idEl.GetString();
            if (!NamespacedId.TryParse(id, out _)) { error = $"不正な ID です: {id}"; return null; }

            string? places = null;
            if (root.TryGetProperty("places_block", out var pEl))
            {
                if (pEl.ValueKind != JsonValueKind.String) { error = "places_block が文字列ではありません"; return null; }
                places = pEl.GetString();
                if (!NamespacedId.TryParse(places, out _)) { error = $"places_block の ID が不正です: {places}"; return null; }
            }
            return new Raw(id!, places);
        }
        catch (JsonException ex)
        {
            error = "JSON 構文エラー: " + ex.Message;
            return null;
        }
    }
}
