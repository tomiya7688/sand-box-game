using System.Text.Json;
using System.Text.Json.Serialization;

namespace SandBox.Core;

/// <summary>
/// ワールド全体の保存情報。チャンク以外で再開に必要な最小限の値。
/// Generator は任意項目（省略時は null）。未知の名前は起動時に警告し、flat で起動する（world.json は書き換えない）。
/// Inventory（プレイヤーのアイテム ID → 個数）も任意項目。省略時は null で、読む側は空のインベントリとして扱う。
/// GeneratorFingerprint（生成定義の指紋。設計 §5.2）も任意項目。古いビルドで保存すると欄は消える。
/// Health（プレイヤーの体力）も任意項目。省略時は null で、読む側は初期値を使う。範囲外は <see cref="PlayerState"/> が丸める。
/// Hunger（プレイヤーの空腹）も任意項目で、扱いは Health と同じ。
/// OtherStats（体力・空腹以外の登録された数値。ID → 値）は任意項目で、world.json のルート直下に ID をキーにして書く（読込では既知の欄以外の整数を拾う）。
/// SpawnX / SpawnY / SpawnZ（リスポーン地点。2027-01-06-bed-time-design §2）も任意項目。3 つそろったときだけ <see cref="Spawn"/> になり、
/// そろっていなければ null で、読む側は初期地点を使う。
/// WorldTime（昼夜の時刻、0..DayLength-1）は任意項目で、省略時は 0。
/// </summary>
public sealed record WorldInfo(long Seed, double PlayerX, double PlayerY, double PlayerZ, long TickCount,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    [property: JsonConverter(typeof(GeneratorNameConverter))] string? Generator = null,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] IReadOnlyDictionary<string, int>? Inventory = null,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] string? GeneratorFingerprint = null,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] int? Health = null,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] int? Hunger = null,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] int? SpawnX = null,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] int? SpawnY = null,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] int? SpawnZ = null,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] int? RespawnCountdown = null,
    int WorldTime = 0,
    [property: JsonIgnore] IReadOnlyDictionary<string, int>? OtherStats = null)
{
    /// <summary>
    /// 保存された数値（<see cref="PlayerState"/> へ渡す ID → 値）。旧の Health / Hunger の欄を <see cref="PlayerStatIds"/> の ID に変える。
    /// 欄が両方無ければ null。PlayerState 自体は旧の欄を知らず、変換はこの読込側だけで行う。
    /// </summary>
    public static IReadOnlyDictionary<string, int>? SavedStats(WorldInfo? info)
    {
        if (info is null) return null;
        var stats = new Dictionary<string, int>(StringComparer.Ordinal);
        if (info.Health is { } health) stats[PlayerStatIds.Health] = health;
        if (info.Hunger is { } hunger) stats[PlayerStatIds.Hunger] = hunger;
        if (info.OtherStats is { } other)
        {
            foreach (var (id, value) in other) stats.TryAdd(id, value);
        }
        return stats.Count == 0 ? null : stats;
    }

    /// <summary>
    /// 保存されたリスポーン地点。SpawnX / SpawnY / SpawnZ が 3 つそろっているときだけ値を返し、無ければ null。
    /// </summary>
    /// <summary>新しいワールドの world.json。プレイヤーが実際に出発する地点（<see cref="SpawnFinder.Find"/> の結果）を SpawnX/Y/Z に入れる。
    /// 旧ワールドは <see cref="WorldInfo"/> の既定（欄なし）のまま読む。</summary>
    public static WorldInfo ForNewWorld(SpawnPoint spawn, long seed, double playerX, double playerY, double playerZ,
        string? generator, string? fingerprint)
    {
        return new WorldInfo(seed, playerX, playerY, playerZ, 0, generator, GeneratorFingerprint: fingerprint,
            SpawnX: spawn.X, SpawnY: spawn.Y, SpawnZ: spawn.Z);
    }

    [JsonIgnore]
    public WorldPos? Spawn => SpawnX is { } x && SpawnY is { } y && SpawnZ is { } z ? new WorldPos(x, y, z) : null;

    /// <summary>
    /// 読んだ "Generator" が文字列でなかったときの JSON 原文（例: <c>123</c>、<c>null</c>）。保存時はこの原文をそのまま書く。
    /// 文字列か無ければ null。Generator（名前）とは別に持つので、数値が文字列に変わらない。
    /// </summary>
    [JsonIgnore]
    public string? GeneratorRawJson { get; init; }
}

/// <summary>
/// "Generator" の読み書き。文字列以外（数値、オブジェクトなど）は破損扱いにせず、JSON の原文を名前として返す。
/// 原文は登録済みの名前と一致しないので、未知の生成器として扱われる。
/// </summary>
internal sealed class GeneratorNameConverter : JsonConverter<string>
{
    public override string? Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options)
    {
        if (reader.TokenType == JsonTokenType.String) return reader.GetString();
        using var doc = JsonDocument.ParseValue(ref reader);
        return doc.RootElement.GetRawText();
    }

    public override void Write(Utf8JsonWriter writer, string value, JsonSerializerOptions options)
        => writer.WriteStringValue(value);
}
