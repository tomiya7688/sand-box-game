using System.Text.Json;

namespace SandBox.Core;

/// <summary>
/// レシピ定義 JSON（mods/&lt;ns&gt;/recipes/*.json）の読み込みと検証。項目と作業台の名前は文字列のまま返し、解決は呼び出し側が行う。
/// 形: {"id": ID, "station": ID, "ingredients": [{"item": ID, "count": 1〜9999}, ...], "result": {"item": ID, "count": 1〜9999}}
/// </summary>
internal static class RecipeJson
{
    private static readonly string[] Allowed = { "id", "station", "ingredients", "result" };
    private static readonly string[] ItemCountAllowed = { "item", "count" };

    public readonly record struct Ingredient(string Item, int Count);

    public readonly record struct Raw(string Id, string Station, IReadOnlyList<Ingredient> Ingredients, Ingredient Result);

    public static Raw? Parse(string json, out string error)
    {
        error = "";
        try
        {
            using var doc = JsonDocument.Parse(json);
            var root = doc.RootElement;
            if (root.ValueKind != JsonValueKind.Object) { error = "ルートがオブジェクトではありません"; return null; }
            if (JsonKeys.TryFindUnknown(root, Allowed, out var unknownKey))
            { error = $"未知のキーです: {unknownKey}"; return null; }
            // 重複したキーは後勝ちで黙って片方が消えるので拒否する（ItemJson と同じ扱い）
            if (JsonKeys.TryFindDuplicate(root, out var dupKey))
            { error = $"キーが重複しています: {dupKey}（1 つだけ書いてください）"; return null; }

            if (!TryNamespacedId(root, "id", out var id, out error)) return null;
            if (!TryNamespacedId(root, "station", out var station, out error)) return null;

            if (!root.TryGetProperty("ingredients", out var ingredientsEl) || ingredientsEl.ValueKind != JsonValueKind.Array)
            { error = JsonPath.Error("ingredients", "ingredients が無いか配列ではありません"); return null; }
            if (ingredientsEl.GetArrayLength() == 0)
            { error = JsonPath.Error("ingredients", "ingredients が空です（材料を 1 つ以上書いてください）"); return null; }

            var ingredients = new List<Ingredient>();
            var seen = new HashSet<string>(StringComparer.Ordinal);
            var i = 0;
            foreach (var el in ingredientsEl.EnumerateArray())
            {
                var path = JsonPath.Index("ingredients", i++);
                if (!TryItemCount(el, path, out var ingredient, out error)) return null;
                if (!seen.Add(ingredient.Item))
                { error = JsonPath.Error(JsonPath.Prop(path, "item"), $"同じ材料が重複しています: {ingredient.Item}"); return null; }
                ingredients.Add(ingredient);
            }

            if (!root.TryGetProperty("result", out var resultEl))
            { error = JsonPath.Error("result", "result が無いか、オブジェクトではありません"); return null; }
            if (!TryItemCount(resultEl, "result", out var result, out error)) return null;

            return new Raw(id, station, ingredients, result);
        }
        // GetString は不正なサロゲートで InvalidOperationException を投げる
        catch (Exception ex) when (ex is JsonException or InvalidOperationException)
        {
            error = "JSON 不正: " + ex.Message;
            return null;
        }
    }

    private static bool TryNamespacedId(JsonElement obj, string key, out string value, out string error)
    {
        value = "";
        error = "";
        if (!obj.TryGetProperty(key, out var el) || el.ValueKind != JsonValueKind.String)
        { error = JsonPath.Error(key, $"{key} が無いか文字列ではありません"); return false; }
        value = el.GetString()!;
        if (!NamespacedId.TryParse(value, out _)) { error = JsonPath.Error(key, $"不正な ID です: {value}"); return false; }
        return true;
    }

    // 材料と完成品の中身 {"item": ID, "count": 1〜9999}。どちらも必須（take / give と同じ規則）。
    private static bool TryItemCount(JsonElement el, string path, out Ingredient value, out string error)
    {
        value = default;
        error = "";
        if (el.ValueKind != JsonValueKind.Object) { error = JsonPath.Error(path, "オブジェクトではありません"); return false; }
        if (JsonKeys.TryFindUnknown(el, ItemCountAllowed, out var unknownKey))
        { error = JsonPath.Error(path, $"未知のキーです: {unknownKey}"); return false; }
        if (JsonKeys.TryFindDuplicate(el, out var dupKey))
        { error = JsonPath.Error(path, $"キーが重複しています: {dupKey}（1 つだけ書いてください）"); return false; }

        var itemPath = JsonPath.Prop(path, "item");
        if (!el.TryGetProperty("item", out var itemEl) || itemEl.ValueKind != JsonValueKind.String)
        { error = JsonPath.Error(itemPath, "item が無いか文字列ではありません"); return false; }
        var item = itemEl.GetString()!;
        if (!NamespacedId.TryParse(item, out _)) { error = JsonPath.Error(itemPath, $"不正な ID です: {item}"); return false; }

        var countPath = JsonPath.Prop(path, "count");
        if (!el.TryGetProperty("count", out var countEl) || countEl.ValueKind != JsonValueKind.Number
            || !countEl.TryGetInt32(out var count))
        { error = JsonPath.Error(countPath, "count が無いか整数ではありません"); return false; }
        if (count < 1 || count > EffectLimits.MaxItemCount)
        { error = JsonPath.Error(countPath, $"count は 1〜{EffectLimits.MaxItemCount} で書いてください: {count}"); return false; }

        value = new Ingredient(item, count);
        return true;
    }
}
