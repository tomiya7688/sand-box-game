using SandBox.Core.Art;

namespace Core.Tests;

// 保存された絵の一覧が、1 つの壊れたファイルで全体を失わないことを守る（#221）。一時フォルダはテストごとに作って消す。
public class ArtListResilienceTests : IDisposable
{
    private readonly string _root;

    public ArtListResilienceTests()
    {
        _root = Path.Combine(Path.GetTempPath(), "sandbox-art-list-" + Guid.NewGuid().ToString("N"));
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
    public void ListNames_OneCorruptMiddleFile_ListsTheGoodOnesAndSkipsTheBadOne()
    {
        var store = new ArtFileStore(_root);
        foreach (string name in new[] { "alpha", "bravo", "charlie" })
        {
            var canvas = new ArtCanvas(16);
            canvas.Paint(3, 3, new ArtColor(10, 20, 30));
            ArtSaveResult saved = store.Save(name, canvas);
            Assert.True(saved.Ok, saved.Error);
        }

        File.WriteAllText(JsonFile("bravo"), "{ not json");

        IReadOnlyList<string> names = store.ListNames();

        Assert.Equal(new[] { "alpha", "charlie" }, names);
    }
}
