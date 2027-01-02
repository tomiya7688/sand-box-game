using System.Text;
using SandBox.Core.Art;

namespace Core.Tests;

// ArtFileStore（絵の保存と読み込み）を Godot なしで守る。一時フォルダはテストごとに作って消す。
public class ArtFileStoreTests : IDisposable
{
    private readonly string _root;

    public ArtFileStoreTests()
    {
        _root = Path.Combine(Path.GetTempPath(), "sandbox-art-store-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(_root);
    }

    public void Dispose()
    {
        if (Directory.Exists(_root))
        {
            Directory.Delete(_root, recursive: true);
        }
    }

    private string TextureDir => Path.Combine(_root, "mods", "base", "textures");

    private string PngFile(string name) => Path.Combine(_root, ArtNames.PngPath(name).Replace('/', Path.DirectorySeparatorChar));

    private string JsonFile(string name) => Path.Combine(_root, ArtNames.JsonPath(name).Replace('/', Path.DirectorySeparatorChar));

    private static ArtCanvas SampleCanvas()
    {
        var canvas = new ArtCanvas(16);
        canvas.Paint(1, 2, new ArtColor(200, 10, 30));
        canvas.Paint(15, 15, new ArtColor(0, 255, 0, 128));
        return canvas;
    }

    [Fact]
    public void Save_WritesJsonAndPng()
    {
        var store = new ArtFileStore(_root);
        ArtCanvas canvas = SampleCanvas();

        ArtSaveResult result = store.Save("stone2", canvas);

        Assert.True(result.Ok);
        Assert.True(result.JsonSaved);
        Assert.True(result.PngSaved);
        Assert.Equal(new[] { "stone2.art.json", "stone2.png" }, Directory.GetFiles(TextureDir).Select(Path.GetFileName).OrderBy(f => f, StringComparer.Ordinal).ToArray());
        Assert.Equal(PngEncoder.Encode(canvas), File.ReadAllBytes(PngFile("stone2")));
        Assert.Equal(Encoding.UTF8.GetBytes(ArtProjectJson.Save(canvas)), File.ReadAllBytes(JsonFile("stone2")));
    }

    [Fact]
    public void Save_FirstTime_OverwroteIsFalse_ThenTrue()
    {
        var store = new ArtFileStore(_root);

        ArtSaveResult first = store.Save("stone2", SampleCanvas());
        ArtSaveResult second = store.Save("stone2", SampleCanvas());

        Assert.False(first.Overwrote);
        Assert.True(second.Overwrote);
        Assert.True(second.Ok);
    }

    [Fact]
    public void Save_64_WritesPng64AndLoadsBack()
    {
        var store = new ArtFileStore(_root);
        var canvas = new ArtCanvas(64);
        canvas.Paint(63, 63, new ArtColor(1, 2, 3));

        ArtSaveResult result = store.Save("big", canvas);

        Assert.True(result.Ok, result.Error);
        byte[] png = File.ReadAllBytes(PngFile("big"));
        // IHDR の幅（16〜19 バイト目）と高さ（20〜23 バイト目）が 64。
        Assert.Equal(new byte[] { 0, 0, 0, 64 }, png[16..20]);
        Assert.Equal(new byte[] { 0, 0, 0, 64 }, png[20..24]);

        bool ok = store.TryLoad("big", out ArtCanvas? loaded, out string error);
        Assert.True(ok, error);
        Assert.Equal(64, loaded!.Size);
    }

    [Fact]
    public void Save_LeavesNoTempFiles()
    {
        var store = new ArtFileStore(_root);

        store.Save("stone2", SampleCanvas());

        Assert.Empty(Directory.GetFiles(TextureDir, "*.tmp"));
    }

    [Fact]
    public void Save_Overwrite_ReplacesContent()
    {
        var store = new ArtFileStore(_root);
        var first = new ArtCanvas(16);
        first.Paint(0, 0, new ArtColor(1, 2, 3));
        var second = new ArtCanvas(16);
        second.Paint(5, 5, new ArtColor(9, 8, 7));

        store.Save("stone2", first);
        store.Save("stone2", second);

        Assert.Equal(PngEncoder.Encode(second), File.ReadAllBytes(PngFile("stone2")));
        Assert.Equal(Encoding.UTF8.GetBytes(ArtProjectJson.Save(second)), File.ReadAllBytes(JsonFile("stone2")));
    }

    [Theory]
    [InlineData("Stone")]
    [InlineData("")]
    [InlineData("../x")]
    [InlineData("a/b")]
    [InlineData("aaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaa")]
    public void Save_InvalidName_Throws(string name)
    {
        var store = new ArtFileStore(_root);

        Assert.Throws<ArgumentException>(() => store.Save(name, SampleCanvas()));
    }

    [Fact]
    public void Save_TargetIsDirectory_ReturnsNotOkAndKeepsOthers()
    {
        var store = new ArtFileStore(_root);
        Directory.CreateDirectory(PngFile("stone2"));

        ArtSaveResult result = store.Save("stone2", SampleCanvas());

        Assert.False(result.Ok);
        Assert.False(result.PngSaved);
        Assert.True(result.JsonSaved);
        Assert.False(string.IsNullOrEmpty(result.Error));
        Assert.Empty(Directory.GetFiles(TextureDir, "*.tmp"));
    }

    [Fact]
    public void TryLoad_RoundTrip_SameComposite()
    {
        var store = new ArtFileStore(_root);
        ArtCanvas original = SampleCanvas();
        original.AddLayer("top");
        store.Save("stone2", original);

        bool ok = store.TryLoad("stone2", out ArtCanvas? loaded, out string error);

        Assert.True(ok);
        Assert.Equal("", error);
        Assert.NotNull(loaded);
        Assert.Equal(original.CompositeRgba(), loaded!.CompositeRgba());
        Assert.Equal(original.ActiveLayerName, loaded.ActiveLayerName);
        Assert.Equal(original.LayerCount, loaded.LayerCount);
    }

    [Fact]
    public void TryLoad_Missing_ReturnsFalseWithError()
    {
        var store = new ArtFileStore(_root);

        bool ok = store.TryLoad("stone2", out ArtCanvas? canvas, out string error);

        Assert.False(ok);
        Assert.Null(canvas);
        Assert.False(string.IsNullOrEmpty(error));
    }

    [Fact]
    public void TryLoad_CorruptJson_ReturnsFalse_NoCanvas()
    {
        var store = new ArtFileStore(_root);
        Directory.CreateDirectory(TextureDir);
        File.WriteAllText(JsonFile("stone2"), "{ broken");

        bool ok = store.TryLoad("stone2", out ArtCanvas? canvas, out string error);

        Assert.False(ok);
        Assert.Null(canvas);
        Assert.False(string.IsNullOrEmpty(error));
    }

    [Fact]
    public void TryLoad_InvalidName_ReturnsFalse()
    {
        var store = new ArtFileStore(_root);

        bool ok = store.TryLoad("../x", out ArtCanvas? canvas, out string error);

        Assert.False(ok);
        Assert.Null(canvas);
        Assert.False(string.IsNullOrEmpty(error));
    }

    [Fact]
    public void ListNames_ReturnsValidNamesSorted()
    {
        var store = new ArtFileStore(_root);
        Directory.CreateDirectory(TextureDir);
        File.WriteAllText(Path.Combine(TextureDir, "b.art.json"), "{}");
        File.WriteAllText(Path.Combine(TextureDir, "a.art.json"), "{}");
        File.WriteAllText(Path.Combine(TextureDir, "Bad.art.json"), "{}");
        File.WriteAllText(Path.Combine(TextureDir, "c.png"), "x");

        IReadOnlyList<string> names = store.ListNames();

        Assert.Equal(new[] { "a", "b" }, names);
    }

    [Fact]
    public void ListNames_NoDirectory_ReturnsEmpty()
    {
        var store = new ArtFileStore(_root);

        Assert.Empty(store.ListNames());
    }
}
