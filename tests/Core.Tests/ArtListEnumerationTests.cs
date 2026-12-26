using SandBox.Core.Art;

namespace Core.Tests;

// ArtFileStore.ListNames が、列挙の途中で IOException が出ても、それまでに読めた名前を残すことを守る（#221）。
// 一時フォルダはテストごとに作って消す。
public class ArtListEnumerationTests : IDisposable
{
    private readonly string _root;

    public ArtListEnumerationTests()
    {
        _root = Path.Combine(Path.GetTempPath(), "sandbox-art-enum-" + Guid.NewGuid().ToString("N"));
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

    // alpha と beta を返したあと、gamma に届く前に IOException を投げる列挙。
    private static IEnumerable<string> FilesThenFailure(string directory)
    {
        yield return Path.Combine(directory, "alpha.art.json");
        yield return Path.Combine(directory, "beta.art.json");
        throw new IOException("列挙の途中で失敗しました");
    }

    [Fact]
    public void ListNames_EnumerationFailsPartway_KeepsNamesReadBeforeFailure()
    {
        Directory.CreateDirectory(TextureDir);
        var store = new ArtFileStore(_root, (source, target) => { }, null, FilesThenFailure);

        IReadOnlyList<string> names = store.ListNames();

        Assert.Equal(new[] { "alpha", "beta" }, names);
    }
}
