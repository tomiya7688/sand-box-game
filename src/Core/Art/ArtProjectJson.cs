using System.Text;
using System.Text.Encodings.Web;
using System.Text.Json;

namespace SandBox.Core.Art;

// sandbox-art v1 の JSON の保存。移植元 project_json.rs に当たる。
// 文字列だけを扱い、ファイルの入出力はしない。キャンバスは変えない（履歴は保存しない）。
public static class ArtProjectJson
{
    // 形式名（format の値）。
    public const string FormatName = "sandbox-art";

    // 形式のバージョン（version の値）。
    public const int Version = 1;

    // キャンバスを 1 行の JSON 文字列にする。レイヤーは下から上の順。
    public static string Save(ArtCanvas canvas)
    {
        using var buffer = new MemoryStream();
        var options = new JsonWriterOptions
        {
            Indented = false,
            Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
        };

        using (var writer = new Utf8JsonWriter(buffer, options))
        {
            writer.WriteStartObject();
            writer.WriteString("format", FormatName);
            writer.WriteNumber("version", Version);
            writer.WriteNumber("width", ArtCanvas.Size);
            writer.WriteNumber("height", ArtCanvas.Size);
            writer.WriteString("active_layer", canvas.ActiveLayerName);

            writer.WriteStartArray("layers");
            foreach (string name in canvas.LayerNames)
            {
                WriteLayer(writer, canvas, name);
            }

            writer.WriteEndArray();
            writer.WriteEndObject();
        }

        return Encoding.UTF8.GetString(buffer.ToArray());
    }

    // 1 枚のレイヤーを書く。画素は行優先（外側が行、内側が列）で 16 x 16 個。
    private static void WriteLayer(Utf8JsonWriter writer, ArtCanvas canvas, string name)
    {
        writer.WriteStartObject();
        writer.WriteString("name", name);
        writer.WriteBoolean("visible", canvas.IsLayerVisible(name));

        writer.WriteStartArray("pixels");
        for (int y = 0; y < ArtCanvas.Size; y++)
        {
            writer.WriteStartArray();
            for (int x = 0; x < ArtCanvas.Size; x++)
            {
                string? hex = ArtColorHex.Encode(canvas.SampleLayer(name, x, y));
                if (hex is null)
                {
                    writer.WriteNullValue();
                }
                else
                {
                    writer.WriteStringValue(hex);
                }
            }

            writer.WriteEndArray();
        }

        writer.WriteEndArray();
        writer.WriteEndObject();
    }
}
