using SandBox.Core.Art;
using Xunit;

namespace Core.Tests;

// Issue #284 項目 1: 大文字小文字だけが違う既存のファイル（Stone.art.json）があると、
// 大文字小文字を区別しない環境（Windows・macOS）で別の絵を読み書きして上書きしてしまう。
// Linux でも、大文字のファイルがあるフォルダでは同じ判定になることを確かめる（Windows・macOS では CI の core-tests で走る）。
public class ArtCaseCollisionTests : IDisposable
{
    private readonly string _root;

    public ArtCaseCollisionTests()
    {
        _root = Path.Combine(Path.GetTempPath(), "sandbox-art-case-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(TextureDir);
    }

    public void Dispose()
    {
        if (Directory.Exists(_root))
        {
            Directory.Delete(_root, recursive: true);
        }
    }

    private string TextureDir => Path.Combine(_root, "mods", "base", "textures");

    [Fact]
    public void Save_WhenOnlyDifferentCaseFileExists_RefusesAndKeepsThatFile()
    {
        // 手で置かれた別の大文字の絵。名前の規則では作れない名前だが、ファイルはある
        string other = Path.Combine(TextureDir, "Stone.art.json");
        File.WriteAllText(other, "{\"keep\":true}");

        var result = new ArtFileStore(_root).Save("stone", new ArtCanvas(16));

        Assert.False(result.Ok);
        Assert.Contains("大文字小文字", result.Error);
        Assert.Equal("{\"keep\":true}", File.ReadAllText(other));
        // Windows・macOS では File.Exists("stone.art.json") が Stone.art.json にも一致するので、実際の名前で確かめる
        Assert.Equal(new[] { "Stone.art.json" }, Directory.GetFiles(TextureDir).Select(Path.GetFileName));
    }

    [Fact]
    public void TryLoad_DoesNotReadDifferentCaseFile()
    {
        // 大文字の Stone.art.json だけがある。読み込みは小文字 stone の絵として読まない
        File.WriteAllText(Path.Combine(TextureDir, "Stone.art.json"), "{\"keep\":true}");

        var ok = new ArtFileStore(_root).TryLoad("stone", out var canvas, out var error);

        Assert.False(ok);
        Assert.Null(canvas);
        Assert.Contains("保存された絵がありません", error);
    }
}
