using System.Text.Json;

namespace SandBox.Core;

/// <summary>worldgen 定義 JSON の読み込みと検証（BiomeJson と同じ扱い: 未知のキーや不正な値は定義ごと拒否する）。</summary>
internal static class WorldGenJson
{
    private static readonly string[] Allowed = { "stone", "water", "water_bed", "sea_level", "noise_cell", "shore_band", "caves", "flat_substitutes", "surface" };
    private static readonly string[] CavesAllowed = { "carve" };
    private static readonly string[] SurfaceAllowed = { "stone", "dirt", "grass" };
    private static readonly string[] SubstituteRoles = { "stone", "dirt", "grass" };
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

            // caves: { "carve": [ブロック名, ...] }。節が無ければ洞窟なし（null）。未知のキーや型違いは定義ごと拒否する
            IReadOnlyList<string>? caveCarve = null;
            if (root.TryGetProperty("caves", out var caves) && caves.ValueKind != JsonValueKind.Null)
            {
                if (caves.ValueKind != JsonValueKind.Object) { error = "caves はオブジェクトである必要があります"; return null; }
                if (JsonKeys.TryFindUnknown(caves, CavesAllowed, out var unknownCaves))
                { error = $"caves に未知のキーがあります: {unknownCaves}"; return null; }
                if (JsonKeys.TryFindDuplicate(caves, out var dupCaves))
                { error = $"caves にキーが重複しています: {dupCaves}（1 つだけ書いてください）"; return null; }
                if (!caves.TryGetProperty("carve", out var carve) || carve.ValueKind != JsonValueKind.Array)
                { error = "caves.carve は配列である必要があります"; return null; }
                var list = new List<string>();
                foreach (var el in carve.EnumerateArray())
                {
                    if (el.ValueKind != JsonValueKind.String) { error = "caves.carve の要素は文字列である必要があります"; return null; }
                    list.Add(el.GetString()!);
                }
                caveCarve = list;
            }

            // flat_substitutes: { "stone": [ID, ...], "dirt": [...], "grass": [...] }。節が無ければ代わりなし（null）。
            // 役割名と ID の形だけを検査する。ID が登録されているかは読み込み側（平らな地形の生成器）で確かめる
            IReadOnlyDictionary<string, IReadOnlyList<string>>? flatSubstitutes = null;
            if (root.TryGetProperty("flat_substitutes", out var subs) && subs.ValueKind != JsonValueKind.Null)
            {
                if (subs.ValueKind != JsonValueKind.Object) { error = "flat_substitutes はオブジェクトである必要があります"; return null; }
                if (JsonKeys.TryFindUnknown(subs, SubstituteRoles, out var unknownRole))
                { error = $"flat_substitutes に未知の役割があります: {unknownRole}（stone・dirt・grass のどれか）"; return null; }
                if (JsonKeys.TryFindDuplicate(subs, out var dupRole))
                { error = $"flat_substitutes にキーが重複しています: {dupRole}（1 つだけ書いてください）"; return null; }
                var map = new Dictionary<string, IReadOnlyList<string>>(StringComparer.Ordinal);
                foreach (var role in subs.EnumerateObject())
                {
                    if (role.Value.ValueKind != JsonValueKind.Array) { error = $"flat_substitutes.{role.Name} は配列である必要があります"; return null; }
                    var ids = new List<string>();
                    foreach (var el in role.Value.EnumerateArray())
                    {
                        if (el.ValueKind != JsonValueKind.String) { error = $"flat_substitutes.{role.Name} の要素は文字列である必要があります"; return null; }
                        ids.Add(el.GetString()!);
                    }
                    map[role.Name] = ids;
                }
                flatSubstitutes = map;
            }

            // surface: { "stone": ID, "dirt": ID, "grass": ID }。節が無ければ null。地形ノイズ生成器の地表の名前に使う。
            // ID の形だけを検査する。登録されているかは生成器を作るとき（レジストリと照合して）確かめる
            SurfaceBlockNames? surface = null;
            if (root.TryGetProperty("surface", out var sf) && sf.ValueKind != JsonValueKind.Null)
            {
                if (sf.ValueKind != JsonValueKind.Object) { error = "surface はオブジェクトである必要があります"; return null; }
                if (JsonKeys.TryFindUnknown(sf, SurfaceAllowed, out var unknownSurface))
                { error = $"surface に未知のキーがあります: {unknownSurface}（stone・dirt・grass のどれか）"; return null; }
                if (JsonKeys.TryFindDuplicate(sf, out var dupSurface))
                { error = $"surface にキーが重複しています: {dupSurface}（1 つだけ書いてください）"; return null; }
                foreach (var key in SurfaceAllowed)
                {
                    if (!BiomeJson.Present(sf, key)) { error = $"surface.{key} がありません"; return null; }
                }
                if (!BiomeJson.TryId(sf, "stone", out var sStone, out error)) return null;
                if (!BiomeJson.TryId(sf, "dirt", out var sDirt, out error)) return null;
                if (!BiomeJson.TryId(sf, "grass", out var sGrass, out error)) return null;
                surface = new SurfaceBlockNames(sStone, sDirt, sGrass);
            }

            return new WorldGenDefinition(id, stone, water, waterBed, seaLevel, noiseCell, shoreBand, caveCarve, flatSubstitutes, surface);
        }
        // GetString は不正なサロゲートで InvalidOperationException を投げる
        catch (Exception ex) when (ex is JsonException or InvalidOperationException)
        {
            error = "JSON 不正: " + ex.Message;
            return null;
        }
    }
}
