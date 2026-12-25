using System.Text.Json;

namespace SandBox.Core;

/// <summary>worldgen 定義 JSON の読込と検証（BiomeJson と同じ扱い: 未知のキーや不正な値は定義ごと拒否する）。</summary>
internal static class WorldGenJson
{
    private static readonly string[] Allowed = { "stone", "water", "water_bed", "sea_level", "noise_cell", "shore_band" };
    private static readonly string[] Required = { "stone", "water", "water_bed", "sea_level", "noise_cell" };

    /// <summary>成功なら定義を返す。失敗なら null を返し、理由を error に入れる。id はファイル名から作った "ns:stem"。</summary>
    public static WorldGenDefinition? Parse(string json, string id, out string error, List<string>? notes = null)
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

            foreach (var key in Required)
            {
                if (!BiomeJson.Present(root, key))
                { error = $"必須のキーがありません: {key}"; return null; }
            }

            if (!BiomeJson.TryId(root, "stone", out var stone, out error)) return null;
            if (!BiomeJson.TryId(root, "water", out var water, out error)) return null;
            if (!BiomeJson.TryId(root, "water_bed", out var waterBed, out error)) return null;
            if (!BiomeJson.TryInt(root, "sea_level", out var seaLevel, out error)) return null;
            if (seaLevel < 1 || seaLevel > Chunk.Height - 2) { error = $"sea_level は 1 以上 {Chunk.Height - 2} 以下である必要があります: {seaLevel}"; return null; }
            if (!BiomeJson.TryInt(root, "noise_cell", out var noiseCell, out error)) return null;
            if (noiseCell < 1 || noiseCell > 256) { error = $"noise_cell は 1 以上 256 以下である必要があります: {noiseCell}"; return null; }
            var shoreBand = 0;
            if (BiomeJson.Present(root, "shore_band"))
            {
                if (!BiomeJson.TryInt(root, "shore_band", out shoreBand, out error)) return null;
                if (shoreBand < 0 || shoreBand > Chunk.SizeXZ) { error = $"shore_band は 0 以上 {Chunk.SizeXZ} 以下である必要があります: {shoreBand}"; return null; }
            }

            return new WorldGenDefinition(id, stone, water, waterBed, seaLevel, noiseCell, shoreBand);
        }
        // GetString は不正なサロゲートで InvalidOperationException を投げる
        catch (Exception ex) when (ex is JsonException or InvalidOperationException)
        {
            error = "JSON 不正: " + ex.Message;
            return null;
        }
    }
}
