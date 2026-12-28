using SandBox.Core.Art;

namespace Core.Tests;

// 新しい名前で初めて保存するとき、PNG の一時ファイルが書けなくても JSON の絵を残す（#490）。
public class ArtFileStoreFirstSaveTests : IDisposable
{
    private readonly string _root;

    public ArtFileStoreFirstSaveTests()
    {
        _root = Path.Combine(Path.GetTempPath(), "sandbox-art-first-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(_root);
    }

    public void Dispose()
    {
        if (Directory.Exists(_root))
        {
            Directory.Delete(_root, recursive: true);
        }
    }

    private string PngFile(string name) => Path.Combine(_root, ArtNames.PngPath(name).Replace('/', Path.DirectorySeparatorChar));

    private string JsonFile(string name) => Path.Combine(_root, ArtNames.JsonPath(name).Replace('/', Path.DirectorySeparatorChar));

    private static ArtCanvas SampleCanvas()
    {
        var canvas = new ArtCanvas(16);
        canvas.Paint(3, 4, new ArtColor(120, 40, 200));
        return canvas;
    }

    [Fact]
    public void Save_FirstSave_PngTempWriteFails_KeepsJson()
    {
        var store = new ArtFileStore(_root);
        // PNG の一時ファイル（<name>.png.tmp）の場所にフォルダがあると、PNG の一時ファイルが書けない。
        Directory.CreateDirectory(PngFile("stone3") + ".tmp");

        ArtSaveResult result = store.Save("stone3", SampleCanvas());

        Assert.False(result.Ok);
        Assert.False(result.PngSaved);
        Assert.True(result.JsonSaved);
        Assert.True(File.Exists(JsonFile("stone3")));
        Assert.Empty(Directory.GetFiles(Path.GetDirectoryName(JsonFile("stone3"))!, "*.tmp"));
    }
}
