using System.Text;
using System.Text.Json.Nodes;
using SandBox.Core.Art;
using Xunit;

namespace Core.Tests.Art;

public class ArtProjectJsonLoadTests
{
    // 1 レイヤーの正しい JSON（Save で作る）。
    private static string ValidJson()
    {
        var canvas = new ArtCanvas(16);
        canvas.Paint(1, 0, new ArtColor(122, 92, 58, 255));
        canvas.Paint(2, 0, new ArtColor(122, 92, 58, 176));
        return ArtProjectJson.Save(canvas);
    }

    private static ArtCanvas BuildRichCanvas()
    {
        var canvas = new ArtCanvas(16);
        canvas.AddLayer("背景");
        canvas.AddLayer("ink");
        canvas.SetLayerVisible(false, "ink");
        canvas.SelectLayer("layer1");
        canvas.Paint(0, 0, new ArtColor(255, 0, 0, 255));
        canvas.Paint(15, 15, new ArtColor(10, 20, 30, 128));
        canvas.SelectLayer("背景");
        canvas.Paint(5, 5, new ArtColor(0, 0, 0, 255));
        return canvas;
    }

    private static string TwoLayerJson()
    {
        var canvas = new ArtCanvas(16);
        canvas.AddLayer("ink");
        return ArtProjectJson.Save(canvas);
    }

    private static string Mutate(string caseName)
    {
        JsonNode root = JsonNode.Parse(TwoLayerJson())!;
        JsonObject obj = root.AsObject();
        JsonArray layers = obj["layers"]!.AsArray();
        JsonObject first = layers[0]!.AsObject();
        JsonObject second = layers[1]!.AsObject();

        switch (caseName)
        {
            case "format-other": obj["format"] = "other"; break;
            case "format-missing": obj.Remove("format"); break;
            case "format-not-string": obj["format"] = 1; break;
            case "version-2": obj["version"] = 2; break;
            case "version-string": obj["version"] = "1"; break;
            case "version-1.0": return root.ToJsonString().Replace("\"version\":1,", "\"version\":1.0,");
            case "version-missing": obj.Remove("version"); break;
            case "width-15": obj["width"] = 15; break;
            case "height-17": obj["height"] = 17; break;
            case "width-missing": obj.Remove("width"); break;
            case "layers-empty": obj["layers"] = new JsonArray(); break;
            case "layers-not-array": obj["layers"] = new JsonObject(); break;
            case "layer-not-object": obj["layers"] = new JsonArray(JsonValue.Create(1)); break;
            case "duplicate-names": second["name"] = "layer1"; break;
            case "blank-name": second["name"] = "  "; break;
            case "padded-name": second["name"] = " ink"; break;
            case "name-not-string": second["name"] = 1; break;
            case "visible-string": first["visible"] = "yes"; break;
            case "visible-missing": first.Remove("visible"); break;
            case "active-missing": obj.Remove("active_layer"); break;
            case "active-unknown": obj["active_layer"] = "無い"; break;
            case "active-not-string": obj["active_layer"] = 1; break;
            case "pixels-missing": first.Remove("pixels"); break;
            case "pixels-15-rows": first["pixels"]!.AsArray().RemoveAt(0); break;
            case "row-15-cells": first["pixels"]![0]!.AsArray().RemoveAt(0); break;
            case "row-not-array": first["pixels"]![0] = 1; break;
            case "colour-bad-hex": first["pixels"]![0]![0] = "#12345Z"; break;
            case "colour-number": first["pixels"]![0]![0] = 5; break;
            case "colour-short": first["pixels"]![0]![0] = "#FFF"; break;
            default: throw new ArgumentException(caseName);
        }

        return root.ToJsonString();
    }

    [Fact]
    public void RoundTrip_PreservesLayersVisibilityActiveAndPixels()
    {
        ArtCanvas original = BuildRichCanvas();

        bool ok = ArtProjectJson.TryLoad(ArtProjectJson.Save(original), out ArtCanvas? loaded, out string error);

        Assert.True(ok, error);
        Assert.NotNull(loaded);
        Assert.Equal(original.LayerNames, loaded!.LayerNames);
        Assert.Equal("背景", loaded.ActiveLayerName);
        foreach (string name in original.LayerNames)
        {
            Assert.Equal(original.IsLayerVisible(name), loaded.IsLayerVisible(name));
            for (int y = 0; y < 16; y++)
            {
                for (int x = 0; x < 16; x++)
                {
                    Assert.Equal(original.SampleLayer(name, x, y), loaded.SampleLayer(name, x, y));
                }
            }
        }

        Assert.Equal(original.CompositeRgba(), loaded.CompositeRgba());
        Assert.Equal(0, loaded.UndoCount);
        Assert.False(loaded.CanUndo);
        Assert.False(loaded.CanRedo);
    }

    [Fact]
    public void RoundTrip_SaveLoadSave_IsIdentical()
    {
        string first = ArtProjectJson.Save(BuildRichCanvas());

        Assert.True(ArtProjectJson.TryLoad(first, out ArtCanvas? loaded, out string error), error);

        Assert.Equal(first, ArtProjectJson.Save(loaded!));
    }

    [Fact]
    public void Load_SpecExample_Loads()
    {
        Assert.True(ArtProjectJson.TryLoad(ValidJson(), out ArtCanvas? canvas, out string error), error);

        Assert.Equal(new ArtColor(122, 92, 58, 255), canvas!.SampleLayer("layer1", 1, 0));
        Assert.Equal(new ArtColor(122, 92, 58, 176), canvas.SampleLayer("layer1", 2, 0));
        Assert.Equal(ArtColor.Transparent, canvas.SampleLayer("layer1", 0, 0));
    }

    [Fact]
    public void Load_EightDigitColors_AlphaFFAccepted_Alpha0Normalised()
    {
        JsonNode root = JsonNode.Parse(ValidJson())!;
        JsonArray row = root["layers"]![0]!["pixels"]![0]!.AsArray();
        row[0] = "#7A5C3AFF";
        row[1] = "#11223300";

        Assert.True(ArtProjectJson.TryLoad(root.ToJsonString(), out ArtCanvas? canvas, out string error), error);

        Assert.Equal(new ArtColor(122, 92, 58, 255), canvas!.SampleLayer("layer1", 0, 0));
        Assert.Equal(new ArtColor(0, 0, 0, 0), canvas.SampleLayer("layer1", 1, 0));
    }

    // 各ケースの不正な箇所を指す、エラーメッセージの一部（ArtProjectJson.Build などのメッセージ）。
    [Theory]
    [InlineData("format-other", "format は")]
    [InlineData("format-missing", "format は")]
    [InlineData("format-not-string", "format は")]
    [InlineData("version-2", "version は整数の 1")]
    [InlineData("version-string", "version は整数の 1")]
    [InlineData("version-1.0", "version は整数の 1")]
    [InlineData("version-missing", "version は整数の 1")]
    [InlineData("width-15", "width は 16")]
    [InlineData("height-17", "height は width と同じ")]
    [InlineData("width-missing", "width は 16")]
    [InlineData("layers-empty", "レイヤーは 1 から")]
    [InlineData("layers-not-array", "layers は配列")]
    [InlineData("layer-not-object", "レイヤー 0 はオブジェクト")]
    [InlineData("duplicate-names", "レイヤー名 \"layer1\" が重複")]
    [InlineData("blank-name", "の名前が空、または前後に空白")]
    [InlineData("padded-name", "の名前が空、または前後に空白")]
    [InlineData("name-not-string", "の name は文字列")]
    [InlineData("visible-string", "の visible は真偽値")]
    [InlineData("visible-missing", "の visible は真偽値")]
    [InlineData("active-missing", "active_layer は文字列")]
    [InlineData("active-unknown", "active_layer \"無い\" に当たるレイヤーがありません")]
    [InlineData("active-not-string", "active_layer は文字列")]
    [InlineData("pixels-missing", "の pixels は 16 行")]
    [InlineData("pixels-15-rows", "の pixels は 16 行")]
    [InlineData("row-15-cells", "行目は 16 個")]
    [InlineData("row-not-array", "行目は 16 個")]
    [InlineData("colour-bad-hex", "\"#12345Z\" が不正")]
    [InlineData("colour-number", "の色は null か文字列")]
    [InlineData("colour-short", "\"#FFF\" が不正")]
    public void Load_Rejects_InvalidDocument(string caseName, string expectedPart)
    {
        bool ok = ArtProjectJson.TryLoad(Mutate(caseName), out ArtCanvas? canvas, out string error);

        Assert.False(ok);
        Assert.Null(canvas);
        Assert.NotEqual("", error);
        Assert.Contains(expectedPart, error, StringComparison.Ordinal);
    }

    // 重複キー・非標準の数値・末尾のゴミ・壊れた文書（段階 2 の読み込みの厳格さ）。
    public static TheoryData<string, string> MalformedDocuments()
    {
        string valid = ValidJson();
        string Inject(string text) => "{" + text + "," + valid[1..];

        return new TheoryData<string, string>
        {
            { "root-duplicate-key", Inject("\"version\":1,\"version\":1") },
            { "duplicate-in-unknown-key", Inject("\"extra\":{\"a\":1,\"a\":2}") },
            { "duplicate-via-escape", valid.Replace("\"name\":\"layer1\"", "\"name\":\"layer1\",\"\\u006eame\":\"layer1\"") },
            { "nan", Inject("\"extra\":NaN") },
            { "infinity", Inject("\"extra\":Infinity") },
            { "trailing-garbage", valid + " {}" },
            { "array-root", "[]" },
            { "null-root", "null" },
            { "empty", "" },
            { "truncated", valid[..(valid.Length / 2)] },
        };
    }

    [Theory]
    [MemberData(nameof(MalformedDocuments))]
    public void Load_RejectsMalformedDocuments(string label, string json)
    {
        bool ok = ArtProjectJson.TryLoad(json, out ArtCanvas? canvas, out string error);

        Assert.False(ok, label);
        Assert.Null(canvas);
        Assert.NotEqual("", error);
    }

    // 対になっていないサロゲートのエスケープ（\ud800）。例外ではなく false で失敗すること。
    public static TheoryData<string, string> LoneSurrogateDocuments()
    {
        string valid = ValidJson();
        const string lone = "\\ud800";

        return new TheoryData<string, string>
        {
            { "root-key", "{\"x" + lone + "\":1," + valid[1..] },
            { "layer-name", valid.Replace("\"layer1\"", "\"layer1" + lone + "\"") },
            { "colour", valid.Replace("\"#7A5C3A\"", "\"#7A5C3A" + lone + "\"") },
        };
    }

    [Theory]
    [MemberData(nameof(LoneSurrogateDocuments))]
    public void Load_LoneSurrogate_ReturnsFalseWithoutThrowing(string label, string json)
    {
        Assert.Contains("\\ud800", json);

        bool ok = ArtProjectJson.TryLoad(json, out ArtCanvas? canvas, out string error);

        Assert.False(ok, label);
        Assert.Null(canvas);
        Assert.NotEqual("", error);
    }

    [Fact]
    public void Load_NestingBoundary_128Ok129Rejected()
    {
        string valid = ValidJson();
        string Nested(int depth) =>
            "{\"extra\":" + new string('[', depth) + new string(']', depth) + "," + valid[1..];

        // ルートの {} も数えて 128 個まで可。
        Assert.True(ArtProjectJson.TryLoad(Nested(127), out _, out string error), error);
        Assert.False(ArtProjectJson.TryLoad(Nested(128), out ArtCanvas? canvas, out _));
        Assert.Null(canvas);
    }

    [Fact]
    public void Load_LayerCountBoundary_64Ok65Rejected()
    {
        static string WithLayers(int count)
        {
            var canvas = new ArtCanvas(16);
            canvas.RenameLayer("l1");
            for (int i = 2; i <= count; i++)
            {
                if (i <= ArtCanvas.MaxLayers)
                {
                    canvas.AddLayer("l" + i);
                }
            }

            JsonNode root = JsonNode.Parse(ArtProjectJson.Save(canvas))!;
            JsonArray layers = root["layers"]!.AsArray();
            while (layers.Count < count)
            {
                JsonNode copy = JsonNode.Parse(layers[0]!.ToJsonString())!;
                copy["name"] = "l" + (layers.Count + 1);
                layers.Add(copy);
            }

            return root.ToJsonString();
        }

        Assert.True(ArtProjectJson.TryLoad(WithLayers(64), out ArtCanvas? ok, out string error), error);
        Assert.Equal(64, ok!.LayerCount);
        Assert.False(ArtProjectJson.TryLoad(WithLayers(65), out ArtCanvas? tooMany, out _));
        Assert.Null(tooMany);
    }

    [Fact]
    public void Load_Failure_ReturnsNullCanvasAndMessage()
    {
        bool failed = ArtProjectJson.TryLoad("{}", out ArtCanvas? canvas, out string error);

        Assert.False(failed);
        Assert.Null(canvas);
        Assert.False(string.IsNullOrEmpty(error));

        Assert.True(ArtProjectJson.TryLoad(ValidJson(), out ArtCanvas? loaded, out string okError));
        Assert.NotNull(loaded);
        Assert.Equal("", okError);
    }

    [Fact]
    public void Load_UnknownExtraKeys_AreIgnored()
    {
        JsonNode root = JsonNode.Parse(ValidJson())!;
        root["extra"] = JsonNode.Parse("{\"a\":[1,2]}");
        root["layers"]![0]!["extra"] = JsonNode.Parse("{\"a\":[1,2]}");

        Assert.True(ArtProjectJson.TryLoad(root.ToJsonString(), out ArtCanvas? canvas, out string error), error);
        Assert.NotNull(canvas);
    }
}
