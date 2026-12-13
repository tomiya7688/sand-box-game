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

    // JSON の深さの上限（ルートの {} [] も数える）。
    private const int MaxDepth = 128;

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
            writer.WriteNumber("width", canvas.Size);
            writer.WriteNumber("height", canvas.Size);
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

    // 1 枚のレイヤーを書く。画素は行優先（外側が行、内側が列）で Size x Size 個。
    private static void WriteLayer(Utf8JsonWriter writer, ArtCanvas canvas, string name)
    {
        writer.WriteStartObject();
        writer.WriteString("name", name);
        writer.WriteBoolean("visible", canvas.IsLayerVisible(name));

        writer.WriteStartArray("pixels");
        for (int y = 0; y < canvas.Size; y++)
        {
            writer.WriteStartArray();
            for (int x = 0; x < canvas.Size; x++)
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

    // JSON 文字列を読み、検証して新しいキャンバスを作る。失敗しても呼び出し側の絵には触れない。
    // 成功で error は ""、失敗で canvas は null、error は日本語のメッセージ。
    public static bool TryLoad(string json, out ArtCanvas? canvas, out string error)
    {
        canvas = null;
        error = "";

        string? problem = ParseAndBuild(json, out ArtCanvas? built);
        if (problem is not null)
        {
            error = problem;
            return false;
        }

        canvas = built;
        return true;
    }

    // 失敗なら理由、成功なら null を返す。
    private static string? ParseAndBuild(string? json, out ArtCanvas? built)
    {
        built = null;
        if (string.IsNullOrWhiteSpace(json))
        {
            return "JSON が空です。";
        }

        byte[] bytes = new UTF8Encoding(false).GetBytes(json);

        string? strictProblem = CheckStrict(bytes);
        if (strictProblem is not null)
        {
            return strictProblem;
        }

        JsonDocument document;
        try
        {
            document = JsonDocument.Parse(bytes, new JsonDocumentOptions { MaxDepth = MaxDepth });
        }
        catch (JsonException exception)
        {
            return "JSON を解析できません: " + exception.Message;
        }

        using (document)
        {
            try
            {
                built = Build(document.RootElement);
                return null;
            }
            catch (FormatException exception)
            {
                return exception.Message;
            }
            catch (InvalidOperationException exception)
            {
                // 対になっていないサロゲート（\ud800 など）は GetString で InvalidOperationException になる。
                return "JSON の文字列を読めません: " + exception.Message;
            }
        }
    }

    // 重複キー・深さ・非標準の数値・末尾のゴミを調べる。System.Text.Json は重複キーを拒否しないので自前で見る。
    private static string? CheckStrict(byte[] bytes)
    {
        var options = new JsonReaderOptions
        {
            MaxDepth = MaxDepth,
            CommentHandling = JsonCommentHandling.Disallow,
            AllowTrailingCommas = false,
        };
        var reader = new Utf8JsonReader(bytes, options);
        var keyStack = new Stack<HashSet<string>?>();
        bool sawToken = false;

        try
        {
            while (reader.Read())
            {
                sawToken = true;
                switch (reader.TokenType)
                {
                    case JsonTokenType.StartObject:
                        keyStack.Push(new HashSet<string>(StringComparer.Ordinal));
                        break;
                    case JsonTokenType.StartArray:
                        keyStack.Push(null);
                        break;
                    case JsonTokenType.EndObject:
                    case JsonTokenType.EndArray:
                        keyStack.Pop();
                        break;
                    case JsonTokenType.PropertyName:
                        string key = reader.GetString()!;
                        if (!keyStack.Peek()!.Add(key))
                        {
                            return $"キー \"{key}\" が重複しています。";
                        }

                        break;
                }
            }
        }
        catch (JsonException exception)
        {
            return "JSON が不正です（深さ・数値・末尾の内容などを確かめてください）: " + exception.Message;
        }
        catch (InvalidOperationException exception)
        {
            // キーに対になっていないサロゲートがあると GetString が InvalidOperationException を投げる。
            return "JSON の文字列を読めません: " + exception.Message;
        }

        return sawToken ? null : "JSON が空です。";
    }

    // 検証してキャンバスを作る。不正なら FormatException。
    private static ArtCanvas Build(JsonElement root)
    {
        if (root.ValueKind != JsonValueKind.Object)
        {
            throw new FormatException("ルートはオブジェクトである必要があります。");
        }

        if (!root.TryGetProperty("format", out JsonElement format)
            || format.ValueKind != JsonValueKind.String
            || format.GetString() != FormatName)
        {
            throw new FormatException($"format は \"{FormatName}\" である必要があります。");
        }

        RequireInteger(root, "version", Version);
        int size = RequireWidth(root);
        RequireHeight(root, size);

        if (!root.TryGetProperty("layers", out JsonElement layersElement)
            || layersElement.ValueKind != JsonValueKind.Array)
        {
            throw new FormatException("layers は配列である必要があります。");
        }

        int count = layersElement.GetArrayLength();
        if (count < 1 || count > ArtCanvas.MaxLayers)
        {
            throw new FormatException($"レイヤーは 1 から {ArtCanvas.MaxLayers} 枚である必要があります（{count} 枚）。");
        }

        var layers = new List<ArtLayer>(count);
        var names = new HashSet<string>(StringComparer.Ordinal);
        foreach (JsonElement layerElement in layersElement.EnumerateArray())
        {
            ArtLayer layer = BuildLayer(layerElement, layers.Count, size);
            if (!names.Add(layer.Name))
            {
                throw new FormatException($"レイヤー名 \"{layer.Name}\" が重複しています。");
            }

            layers.Add(layer);
        }

        if (!root.TryGetProperty("active_layer", out JsonElement active)
            || active.ValueKind != JsonValueKind.String)
        {
            throw new FormatException("active_layer は文字列で必須です。");
        }

        string activeName = active.GetString()!;
        int activeIndex = layers.FindIndex(layer => layer.Name == activeName);
        if (activeIndex < 0)
        {
            throw new FormatException($"active_layer \"{activeName}\" に当たるレイヤーがありません。");
        }

        var canvas = new ArtCanvas(size);
        canvas.Restore(new ArtSnapshot(layers, activeIndex));
        return canvas;
    }

    // 整数で、値が期待どおりであることを確かめる（1.0 や "1" は拒否）。
    private static void RequireInteger(JsonElement root, string key, int expected)
    {
        if (!root.TryGetProperty(key, out JsonElement value)
            || value.ValueKind != JsonValueKind.Number
            || value.GetRawText() != expected.ToString(System.Globalization.CultureInfo.InvariantCulture))
        {
            throw new FormatException($"{key} は整数の {expected} である必要があります。");
        }
    }

    // width を読む。整数の表記で、16・32・64 のいずれかだけ通す（1.0 や "32" は拒否）。
    private static int RequireWidth(JsonElement root)
    {
        if (root.TryGetProperty("width", out JsonElement value) && value.ValueKind == JsonValueKind.Number)
        {
            string text = value.GetRawText();
            foreach (int allowed in ArtCanvas.AllowedSizes)
            {
                if (text == allowed.ToString(System.Globalization.CultureInfo.InvariantCulture))
                {
                    return allowed;
                }
            }
        }

        throw new FormatException("width は 16・32・64 のいずれかの整数である必要があります。");
    }

    // height は width と同じ値である必要がある（正方形のみ）。
    private static void RequireHeight(JsonElement root, int width)
    {
        if (!root.TryGetProperty("height", out JsonElement value)
            || value.ValueKind != JsonValueKind.Number
            || value.GetRawText() != width.ToString(System.Globalization.CultureInfo.InvariantCulture))
        {
            throw new FormatException("height は width と同じ値である必要があります。");
        }
    }

    // 1 枚のレイヤーを読む。画素は size 行、各行 size 個である必要がある。
    private static ArtLayer BuildLayer(JsonElement element, int index, int size)
    {
        if (element.ValueKind != JsonValueKind.Object)
        {
            throw new FormatException($"レイヤー {index} はオブジェクトである必要があります。");
        }

        if (!element.TryGetProperty("name", out JsonElement nameElement)
            || nameElement.ValueKind != JsonValueKind.String)
        {
            throw new FormatException($"レイヤー {index} の name は文字列である必要があります。");
        }

        string name = nameElement.GetString()!;
        if (name.Length == 0 || name.Trim() != name)
        {
            throw new FormatException($"レイヤー {index} の名前が空、または前後に空白があります。");
        }

        if (!element.TryGetProperty("visible", out JsonElement visible)
            || (visible.ValueKind != JsonValueKind.True && visible.ValueKind != JsonValueKind.False))
        {
            throw new FormatException($"レイヤー \"{name}\" の visible は真偽値で必須です。");
        }

        if (!element.TryGetProperty("pixels", out JsonElement pixels)
            || pixels.ValueKind != JsonValueKind.Array
            || pixels.GetArrayLength() != size)
        {
            throw new FormatException($"レイヤー \"{name}\" の pixels は {size} 行の配列である必要があります。");
        }

        var layer = new ArtLayer(name, size) { Visible = visible.ValueKind == JsonValueKind.True };
        int y = 0;
        foreach (JsonElement row in pixels.EnumerateArray())
        {
            if (row.ValueKind != JsonValueKind.Array || row.GetArrayLength() != size)
            {
                throw new FormatException($"レイヤー \"{name}\" の {y} 行目は {size} 個の配列である必要があります。");
            }

            int x = 0;
            foreach (JsonElement cell in row.EnumerateArray())
            {
                string? text;
                if (cell.ValueKind == JsonValueKind.Null)
                {
                    text = null;
                }
                else if (cell.ValueKind == JsonValueKind.String)
                {
                    text = cell.GetString();
                }
                else
                {
                    throw new FormatException($"レイヤー \"{name}\" の ({x},{y}) の色は null か文字列である必要があります。");
                }

                if (!ArtColorHex.TryDecode(text, out ArtColor color))
                {
                    throw new FormatException($"レイヤー \"{name}\" の ({x},{y}) の色 \"{text}\" が不正です。");
                }

                layer.Pixels[y * size + x] = color;
                x++;
            }

            y++;
        }

        return layer;
    }
}
