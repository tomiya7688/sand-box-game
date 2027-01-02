using System.Text.Json;

namespace SandBox.Core;

/// <summary>鉱石定義 JSON の読み込みと検証（BiomeJson と同じ扱い）。y=0 は掘らないので min_y は 1 以上。</summary>
internal static class OreJson
{
    private static readonly string[] Allowed = { "block", "min_y", "max_y", "attempts", "size" };

    /// <summary>成功なら定義を返す。失敗なら null を返し、理由を error に入れる。id はファイル名から作った "ns:stem"。</summary>
    public static OreDefinition? Parse(string json, string id, out string error, List<string>? notes = null)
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

            foreach (var key in Allowed) BehaviorJson.NoteIfNull(root, key, "", notes);

            foreach (var key in Allowed)
            {
                if (!BiomeJson.Present(root, key))
                { error = $"必須のキーがありません: {key}"; return null; }
            }

            if (!BiomeJson.TryId(root, "block", out var block, out error)) return null;
            if (!BiomeJson.TryInt(root, "min_y", out var minY, out error)) return null;
            if (!BiomeJson.TryInt(root, "max_y", out var maxY, out error)) return null;
            if (!BiomeJson.TryInt(root, "attempts", out var attempts, out error)) return null;
            if (!BiomeJson.TryInt(root, "size", out var size, out error)) return null;

            if (minY < 1 || maxY > Chunk.Height - 1) { error = $"min_y と max_y は 1 以上 {Chunk.Height - 1} 以下である必要があります: {minY}〜{maxY}"; return null; }
            if (minY > maxY) { error = $"min_y が max_y より大きい: {minY} > {maxY}"; return null; }
            if (attempts < 0 || attempts > 1000) { error = $"attempts は 0 以上 1000 以下である必要があります: {attempts}"; return null; }
            if (size < 1 || size > Chunk.SizeXZ) { error = $"size は 1 以上 {Chunk.SizeXZ} 以下である必要があります: {size}"; return null; }

            return new OreDefinition(id, block, minY, maxY, attempts, size);
        }
        catch (Exception ex) when (ex is JsonException or InvalidOperationException)
        {
            error = "JSON 不正: " + ex.Message;
            return null;
        }
    }
}
