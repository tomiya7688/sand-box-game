using System.Text.Json;
using System.Text.Json.Serialization;

namespace SandBox.Core;

/// <summary>
/// ワールド全体の保存情報。チャンク以外で再開に必要な最小限の値。
/// Generator は任意項目（省略時は null）。未知の名前は起動時に警告し、flat で起動する（world.json は書き換えない）。
/// </summary>
public sealed record WorldInfo(long Seed, double PlayerX, double PlayerY, double PlayerZ, long TickCount,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    [property: JsonConverter(typeof(GeneratorNameConverter))] string? Generator = null);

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
