using System.Text;
using System.Text.Json;
using SandBox.Core.Art;

namespace Core.Tests;

// sandbox-art v1 の width / height（16・32・64）の読み書きを守る。
public class ArtProjectJsonSizeTests
{
    // width・height と行列の数を指定して 1 枚の JSON 文字列を作る（値は生の JSON 断片）。
    // firstCell は (0,0) の値の生の JSON 断片（既定は null）。
    private static string MakeJsonRaw(string widthRaw, string heightRaw, int rows, int cols, string firstCell = "null")
    {
        var builder = new StringBuilder();
        builder.Append("{\"format\":\"sandbox-art\",\"version\":1,\"width\":").Append(widthRaw);
        builder.Append(",\"height\":").Append(heightRaw);
        builder.Append(",\"active_layer\":\"layer1\",\"layers\":[{\"name\":\"layer1\",\"visible\":true,\"pixels\":[");
        for (int y = 0; y < rows; y++)
        {
            if (y > 0)
            {
                builder.Append(',');
            }

            builder.Append('[');
            for (int x = 0; x < cols; x++)
            {
                if (x > 0)
                {
                    builder.Append(',');
                }

                builder.Append(x == 0 && y == 0 ? firstCell : "null");
            }

            builder.Append(']');
        }

        builder.Append("]}]}");
        return builder.ToString();
    }

    private static string MakeJson(int width, int height, int rows, int cols, string firstCell = "null")
    {
        return MakeJsonRaw(width.ToString(System.Globalization.CultureInfo.InvariantCulture),
            height.ToString(System.Globalization.CultureInfo.InvariantCulture), rows, cols, firstCell);
    }

    [Theory]
    [InlineData(16)]
    [InlineData(32)]
    [InlineData(64)]
    public void Save_WritesWidthAndHeight(int size)
    {
        var canvas = new ArtCanvas(size);

        using JsonDocument document = JsonDocument.Parse(ArtProjectJson.Save(canvas));
        JsonElement root = document.RootElement;
        JsonElement pixels = root.GetProperty("layers")[0].GetProperty("pixels");

        Assert.Equal(size, root.GetProperty("width").GetInt32());
        Assert.Equal(size, root.GetProperty("height").GetInt32());
        Assert.Equal(size, pixels.GetArrayLength());
        for (int y = 0; y < size; y++)
        {
            Assert.Equal(size, pixels[y].GetArrayLength());
        }
    }

    [Theory]
    [InlineData(16)]
    [InlineData(32)]
    [InlineData(64)]
    public void RoundTrip_KeepsSizeAndPixels(int size)
    {
        var canvas = new ArtCanvas(size);
        var color = new ArtColor(10, 20, 30, 128);
        canvas.Paint(size - 1, size - 1, color);
        string json = ArtProjectJson.Save(canvas);

        bool ok = ArtProjectJson.TryLoad(json, out ArtCanvas? loaded, out string error);

        Assert.True(ok, error);
        Assert.NotNull(loaded);
        Assert.Equal(size, loaded!.Size);
        Assert.Equal(color, loaded.Sample(size - 1, size - 1));
        Assert.Equal(json, ArtProjectJson.Save(loaded));
    }

    [Fact]
    public void Load_Existing16File_ReadsUnchanged()
    {
        // 16 の既存ファイル（移行処理なし）。(0,0) だけ赤。
        string json = MakeJson(16, 16, 16, 16, firstCell: "\"#FF0000\"");

        bool ok = ArtProjectJson.TryLoad(json, out ArtCanvas? loaded, out string error);

        Assert.True(ok, error);
        Assert.NotNull(loaded);
        Assert.Equal(16, loaded!.Size);
        Assert.Equal(new ArtColor(255, 0, 0, 255), loaded.Sample(0, 0));

        // 再保存して読み直しても同じ画素。
        bool again = ArtProjectJson.TryLoad(ArtProjectJson.Save(loaded), out ArtCanvas? reloaded, out string againError);
        Assert.True(again, againError);
        Assert.Equal(new ArtColor(255, 0, 0, 255), reloaded!.Sample(0, 0));
    }

    [Theory]
    [InlineData(48, 48, 48, "width")]
    [InlineData(8, 8, 8, "width")]
    [InlineData(0, 0, 16, "width")]
    [InlineData(128, 128, 16, "width")]
    [InlineData(32, 16, 32, "height")]
    [InlineData(16, 32, 16, "height")]
    [InlineData(64, 32, 64, "height")]
    public void Load_RejectsBadSize(int width, int height, int pixelSide, string errorContains)
    {
        string json = MakeJson(width, height, pixelSide, pixelSide);

        bool ok = ArtProjectJson.TryLoad(json, out ArtCanvas? canvas, out string error);

        Assert.False(ok);
        Assert.Null(canvas);
        Assert.Contains(errorContains, error);
    }

    [Fact]
    public void Load_RejectsWrongRowCountForDeclaredSize()
    {
        // 宣言は 32 だが行は 16 しかない。
        string json = MakeJson(32, 32, 16, 32);

        bool ok = ArtProjectJson.TryLoad(json, out ArtCanvas? canvas, out string error);

        Assert.False(ok);
        Assert.Null(canvas);
        Assert.Contains("32", error);
    }

    [Fact]
    public void Load_RejectsWrongColumnCountForDeclaredSize()
    {
        // 宣言は 32 で行は 32 あるが、列は 16 しかない。
        string json = MakeJson(32, 32, 32, 16);

        bool ok = ArtProjectJson.TryLoad(json, out ArtCanvas? canvas, out string error);

        Assert.False(ok);
        Assert.Null(canvas);
        Assert.Contains("32", error);
    }

    [Theory]
    [InlineData("32.0", "32")]
    [InlineData("\"32\"", "32")]
    public void Load_RejectsNonIntegerWidth(string widthRaw, string heightRaw)
    {
        string json = MakeJsonRaw(widthRaw, heightRaw, 32, 32);

        bool ok = ArtProjectJson.TryLoad(json, out ArtCanvas? canvas, out string error);

        Assert.False(ok);
        Assert.Null(canvas);
        Assert.Contains("width", error);
    }
}
