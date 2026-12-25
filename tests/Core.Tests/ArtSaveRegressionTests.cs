using System.Text;
using SandBox.Core.Art;

namespace Core.Tests;

// Issue #219: PNG の書き込みが失敗したとき、先に書いた JSON が新しい内容のまま残り、
// ゲームが読む PNG（旧版）と食い違う。PNG が書けない状態を一時ファイルの場所に作って再現する。
public class ArtSaveRegressionTests : IDisposable
{
    private readonly string _root;

    public ArtSaveRegressionTests()
    {
        _root = Path.Combine(Path.GetTempPath(), "sandbox-art-219-" + Guid.NewGuid().ToString("N"));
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
    public void Save_WhenPngWriteFails_KeepsJsonMatchingThePreviousPng()
    {
        var store = new ArtFileStore(_root);
        var first = new ArtCanvas(16);
        first.Paint(0, 0, new ArtColor(1, 2, 3));
        var second = new ArtCanvas(16);
        second.Paint(5, 5, new ArtColor(9, 8, 7));

        ArtSaveResult before = store.Save("stone2", first);
        Assert.True(before.Ok, before.Error);

        // PNG の一時ファイルの場所をふさぎ、PNG の書き込みを失敗させる。
        Directory.CreateDirectory(PngFile("stone2") + ".tmp");

        ArtSaveResult result = store.Save("stone2", second);

        Assert.False(result.Ok);
        Assert.False(result.PngSaved);
        // 失敗後も、ゲームが読む PNG（first）と、編集側の JSON が食い違わないこと。
        Assert.Equal(PngEncoder.Encode(first), File.ReadAllBytes(PngFile("stone2")));
        Assert.Equal(Encoding.UTF8.GetBytes(ArtProjectJson.Save(first)), File.ReadAllBytes(JsonFile("stone2")));
    }
}
