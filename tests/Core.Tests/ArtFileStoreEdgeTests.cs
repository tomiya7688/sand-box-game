using SandBox.Core.Art;

namespace Core.Tests;

// ArtFileStore の欠けた入力（空のフォルダ、壊れたファイル、区切り文字を含む名前）を守る。一時フォルダはテストごとに作って消す。
public class ArtFileStoreEdgeTests : IDisposable
{
    private readonly string _root;

    public ArtFileStoreEdgeTests()
    {
        _root = Path.Combine(Path.GetTempPath(), "sandbox-art-edge-" + Guid.NewGuid().ToString("N"));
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

    private string JsonFile(string name) => Path.Combine(_root, ArtNames.JsonPath(name).Replace('/', Path.DirectorySeparatorChar));

    [Fact]
    public void ListNames_EmptyFolder_ReturnsEmptyList()
    {
        Directory.CreateDirectory(TextureDir);
        var store = new ArtFileStore(_root);

        IReadOnlyList<string> names = store.ListNames();

        Assert.NotNull(names);
        Assert.Empty(names);
    }

    [Fact]
    public void ListNames_FolderWithOnlyNonArtFiles_ReturnsEmptyList()
    {
        Directory.CreateDirectory(TextureDir);
        File.WriteAllText(Path.Combine(TextureDir, "notes.txt"), "x");
        File.WriteAllBytes(Path.Combine(TextureDir, "stone.png"), new byte[] { 1, 2, 3 });
        var store = new ArtFileStore(_root);

        Assert.Empty(store.ListNames());
    }

    [Fact]
    public void Load_FolderWithCorruptArt_ReportsItAndStillLoadsValidSibling()
    {
        Directory.CreateDirectory(TextureDir);
        File.WriteAllText(Path.Combine(TextureDir, "broken.art.json"), "{ not json");
        var store = new ArtFileStore(_root);
        var good = new ArtCanvas(16);
        good.Paint(3, 3, new ArtColor(10, 20, 30));
        ArtSaveResult saved = store.Save("good", good);
        Assert.True(saved.Ok, saved.Error);

        // 一覧は壊れたファイルの名前も返す（中身は読まない）。例外は投げない。
        IReadOnlyList<string> names = store.ListNames();
        Assert.Equal(new[] { "broken", "good" }, names);

        // 壊れた方は失敗として報告され、絵は作られない。
        bool brokenOk = store.TryLoad("broken", out ArtCanvas? brokenCanvas, out string brokenError);
        Assert.False(brokenOk);
        Assert.Null(brokenCanvas);
        Assert.False(string.IsNullOrEmpty(brokenError));

        // 同じフォルダの正常な方は、壊れたファイルがあっても読める。
        bool goodOk = store.TryLoad("good", out ArtCanvas? goodCanvas, out string goodError);
        Assert.True(goodOk, goodError);
        Assert.NotNull(goodCanvas);
        Assert.Equal(16, goodCanvas!.Size);
    }

    [Fact]
    public void TryLoad_NameWithBackslash_ReturnsFalse_AndReadsNothing()
    {
        Directory.CreateDirectory(TextureDir);
        // 区切り文字を使ってフォルダの外のファイルを指そうとしても、読まれないこと。
        string outside = Path.Combine(_root, "secret.art.json");
        File.WriteAllText(outside, "{}");
        var store = new ArtFileStore(_root);

        bool ok = store.TryLoad("..\\secret", out ArtCanvas? canvas, out string error);

        Assert.False(ok);
        Assert.Null(canvas);
        Assert.False(string.IsNullOrEmpty(error));
    }

    [Fact]
    public void TryLoad_NameWithForwardSlash_ReturnsFalse_AndDoesNotTouchFiles()
    {
        Directory.CreateDirectory(TextureDir);
        var store = new ArtFileStore(_root);

        bool ok = store.TryLoad("a/b", out ArtCanvas? canvas, out string error);

        Assert.False(ok);
        Assert.Null(canvas);
        Assert.False(string.IsNullOrEmpty(error));
        Assert.Empty(Directory.GetFileSystemEntries(TextureDir));
    }

    [Fact]
    public void Save_NameWithBackslash_Throws_AndWritesNothing()
    {
        var store = new ArtFileStore(_root);

        Assert.Throws<ArgumentException>(() => store.Save("a\\b", new ArtCanvas(16)));

        Assert.False(Directory.Exists(TextureDir));
        Assert.False(File.Exists(JsonFile("a")));
    }
}
