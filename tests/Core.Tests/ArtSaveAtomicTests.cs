using SandBox.Core.Art;

namespace Core.Tests;

// Issue #490: 新しい絵の PNG の一時ファイルが書けないとき、JSON は残し、PNG が失敗したことを結果で報告する。
public class ArtSaveAtomicTests : IDisposable
{
    private readonly string _root;

    public ArtSaveAtomicTests()
    {
        _root = Path.Combine(Path.GetTempPath(), "sandbox-art-490-" + Guid.NewGuid().ToString("N"));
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

    [Fact]
    public void Save_NewArt_WhenPngTempCannotBeWritten_KeepsJsonAndReportsPngFailure()
    {
        var store = new ArtFileStore(_root);
        // PNG の一時ファイル（<name>.png.tmp）の場所にフォルダがあると、PNG の一時ファイルは書けない。
        Directory.CreateDirectory(PngFile("stone4") + ".tmp");
        var canvas = new ArtCanvas(16);
        canvas.Paint(3, 4, new ArtColor(120, 40, 200));

        ArtSaveResult result = store.Save("stone4", canvas);

        Assert.False(result.Ok);
        Assert.False(result.PngSaved);
        Assert.True(result.JsonSaved);
        Assert.False(string.IsNullOrWhiteSpace(result.Error));
        Assert.Contains("PNG", result.Error);
        Assert.True(File.Exists(JsonFile("stone4")), "PNG が失敗しても JSON は残す契約");
        Assert.False(File.Exists(PngFile("stone4")));
        Assert.Empty(Directory.GetFiles(Path.GetDirectoryName(JsonFile("stone4"))!, "*.tmp"));
    }
}
