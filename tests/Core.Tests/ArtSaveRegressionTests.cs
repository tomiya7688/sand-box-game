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

    private (ArtCanvas First, ArtCanvas Second) SaveFirst()
    {
        var first = new ArtCanvas(16);
        first.Paint(0, 0, new ArtColor(1, 2, 3));
        var second = new ArtCanvas(16);
        second.Paint(5, 5, new ArtColor(9, 8, 7));
        ArtSaveResult before = new ArtFileStore(_root).Save("stone2", first);
        Assert.True(before.Ok, before.Error);
        return (first, second);
    }

    private void AssertJsonIs(ArtCanvas canvas) =>
        Assert.Equal(Encoding.UTF8.GetBytes(ArtProjectJson.Save(canvas)), File.ReadAllBytes(JsonFile("stone2")));

    private void AssertPngIs(ArtCanvas canvas) =>
        Assert.Equal(PngEncoder.Encode(canvas), File.ReadAllBytes(PngFile("stone2")));

    // PNG の置き換えが失敗し、その時点から JSON も書けない（＝戻せない）場合でも、JSON を新しいまま残さない。
    [Fact]
    public void Save_WhenPngReplaceAndJsonRestoreBothFail_JsonIsNotLeftNew()
    {
        (ArtCanvas first, ArtCanvas second) = SaveFirst();
        FileStream? jsonLock = null;
        ArtSaveResult result;
        try
        {
            var store = new ArtFileStore(_root, (source, target) =>
            {
                if (target == PngFile("stone2"))
                {
                    jsonLock ??= new FileStream(JsonFile("stone2"), FileMode.Open, FileAccess.Read, FileShare.None);
                    throw new IOException("PNG の置き換えに失敗");
                }

                File.Move(source, target, overwrite: true);
            });
            result = store.Save("stone2", second);
        }
        finally
        {
            jsonLock?.Dispose();
        }

        Assert.NotNull(jsonLock);
        Assert.False(result.Ok);
        AssertJsonIs(first);
        AssertPngIs(first);
        Assert.False(result.JsonSaved);
        Assert.False(result.PngSaved);
        Assert.Contains("PNG の置き換えに失敗", result.Error);
    }

    [Fact]
    public void Save_WhenJsonReplaceFails_RestoresPng()
    {
        (ArtCanvas first, ArtCanvas second) = SaveFirst();
        var store = new ArtFileStore(_root, (source, target) =>
        {
            if (target == JsonFile("stone2"))
            {
                throw new IOException("JSON の置き換えに失敗");
            }

            File.Move(source, target, overwrite: true);
        });

        ArtSaveResult result = store.Save("stone2", second);

        Assert.False(result.Ok);
        Assert.False(result.JsonSaved);
        Assert.False(result.PngSaved);
        AssertJsonIs(first);
        AssertPngIs(first);
        Assert.False(File.Exists(PngFile("stone2") + ".bak"));
    }

    // PNG を戻すことにも失敗したら、結果で分かるようにし、保存前の PNG の控えを消さない。
    [Fact]
    public void Save_WhenJsonReplaceAndPngRestoreBothFail_ReportsAndKeepsBackup()
    {
        (ArtCanvas first, ArtCanvas second) = SaveFirst();
        string backup = PngFile("stone2") + ".bak";
        var store = new ArtFileStore(_root, (source, target) =>
        {
            if (target == JsonFile("stone2") || source == backup)
            {
                throw new IOException("置き換えに失敗");
            }

            File.Move(source, target, overwrite: true);
        });

        ArtSaveResult result = store.Save("stone2", second);

        Assert.False(result.Ok);
        Assert.False(result.JsonSaved);
        Assert.True(result.PngSaved);
        Assert.Contains("PNG を元に戻せません", result.Error);
        AssertJsonIs(first);
        Assert.Equal(PngEncoder.Encode(first), File.ReadAllBytes(backup));
    }
}
