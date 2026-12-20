using System.Text.Json;
using SandBox.Core.Art;

namespace Core.Tests;

// ArtProjectJson.Save（sandbox-art v1 の保存）を守る。
public class ArtProjectJsonSaveTests
{
    [Fact]
    public void Save_SingleLayer_MatchesExactText()
    {
        // 仕様書 §7 の例と同じ値。
        var canvas = new ArtCanvas(16);
        canvas.Paint(1, 0, new ArtColor(122, 92, 58, 255));
        canvas.Paint(2, 0, new ArtColor(122, 92, 58, 176));

        string actual = ArtProjectJson.Save(canvas);

        var expected = new System.Text.StringBuilder();
        expected.Append("{\"format\":\"sandbox-art\",\"version\":1,\"width\":16,\"height\":16,");
        expected.Append("\"active_layer\":\"layer1\",\"layers\":[{\"name\":\"layer1\",\"visible\":true,\"pixels\":[");
        for (int y = 0; y < 16; y++)
        {
            if (y > 0)
            {
                expected.Append(',');
            }

            expected.Append('[');
            for (int x = 0; x < 16; x++)
            {
                if (x > 0)
                {
                    expected.Append(',');
                }

                string value = (x, y) switch
                {
                    (1, 0) => "\"#7A5C3A\"",
                    (2, 0) => "\"#7A5C3AB0\"",
                    _ => "null",
                };
                expected.Append(value);
            }

            expected.Append(']');
        }

        expected.Append("]}]}");
        Assert.Equal(expected.ToString(), actual);
    }

    [Fact]
    public void Save_BlackIsNotNull()
    {
        var canvas = new ArtCanvas(16);
        canvas.Paint(0, 0, new ArtColor(0, 0, 0, 255));

        string actual = ArtProjectJson.Save(canvas);

        Assert.Equal(1, CountOccurrences(actual, "\"#000000\""));
        using JsonDocument document = JsonDocument.Parse(actual);
        JsonElement pixels = document.RootElement.GetProperty("layers")[0].GetProperty("pixels");
        Assert.Equal("#000000", pixels[0][0].GetString());
        Assert.Equal(JsonValueKind.Null, pixels[0][1].ValueKind);
    }

    [Fact]
    public void Save_TwoLayers_OrderVisibilityAndActive()
    {
        var canvas = new ArtCanvas(16);
        canvas.AddLayer("ink");
        canvas.SetLayerVisible(false);
        canvas.SelectLayer("layer1");

        using JsonDocument document = JsonDocument.Parse(ArtProjectJson.Save(canvas));
        JsonElement root = document.RootElement;
        JsonElement layers = root.GetProperty("layers");

        Assert.Equal("layer1", layers[0].GetProperty("name").GetString());
        Assert.Equal("ink", layers[1].GetProperty("name").GetString());
        Assert.False(layers[1].GetProperty("visible").GetBoolean());
        Assert.Equal("layer1", root.GetProperty("active_layer").GetString());
        Assert.Equal(2, layers.GetArrayLength());
    }

    [Fact]
    public void Save_DoesNotChangeCanvasAndIsDeterministic()
    {
        var canvas = new ArtCanvas(16);
        canvas.Paint(3, 4, new ArtColor(10, 20, 30, 128));
        canvas.AddLayer("ink");
        canvas.Paint(7, 8, new ArtColor(200, 100, 50, 255));
        canvas.SelectLayer("layer1");
        int undoCountBefore = canvas.UndoCount;
        byte[] rgbaBefore = canvas.CompositeRgba();
        var layerPixelsBefore = canvas.LayerNames.ToDictionary(name => name, name => LayerPixels(canvas, name));

        string first = ArtProjectJson.Save(canvas);
        string second = ArtProjectJson.Save(canvas);

        Assert.Equal(first, second);
        Assert.Equal(undoCountBefore, canvas.UndoCount);
        Assert.Equal(rgbaBefore, canvas.CompositeRgba());
        foreach (string name in canvas.LayerNames)
        {
            Assert.Equal(layerPixelsBefore[name], LayerPixels(canvas, name));
        }
    }

    // レイヤーの全画素を行優先で読む（SampleLayer を使う）。
    private static ArtColor[] LayerPixels(ArtCanvas canvas, string name)
    {
        var pixels = new ArtColor[canvas.Size * canvas.Size];
        for (int y = 0; y < canvas.Size; y++)
        {
            for (int x = 0; x < canvas.Size; x++)
            {
                pixels[y * canvas.Size + x] = canvas.SampleLayer(name, x, y);
            }
        }

        return pixels;
    }

    [Fact]
    public void Save_NonAsciiLayerName_IsNotEscaped()
    {
        var canvas = new ArtCanvas(16);
        canvas.AddLayer("背景");

        string actual = ArtProjectJson.Save(canvas);

        Assert.Contains("\"name\":\"背景\"", actual);
        Assert.DoesNotContain("\\u", actual);
    }

    // 文字列の出現回数を数える。
    private static int CountOccurrences(string text, string part)
    {
        int count = 0;
        int index = 0;
        while ((index = text.IndexOf(part, index, StringComparison.Ordinal)) >= 0)
        {
            count++;
            index += part.Length;
        }

        return count;
    }
}
