using SandBox.Core.Art;

namespace Core.Tests;

// Issue #220: 一時ファイルをディスクまで書き切る前に置き換えると、電源断で置き換え後のファイルが空や途中までになる。
// 実際の電源断は起こせないので、置き換える時点で一時ファイルが書き切られていることを確かめる。
public class ArtAtomicSaveTests : IDisposable
{
    private readonly string _root = Path.Combine(Path.GetTempPath(), "sandbox-art-220-" + Guid.NewGuid().ToString("N"));

    public void Dispose()
    {
        if (Directory.Exists(_root))
        {
            Directory.Delete(_root, recursive: true);
        }
    }

    [Fact]
    public void Save_FlushesEachTemporaryFileToDiskBeforeMovingItIntoPlace()
    {
        var flushed = new Dictionary<string, long>(StringComparer.Ordinal);
        var moved = new List<string>();
        var store = new ArtFileStore(
            _root,
            (source, target) =>
            {
                Assert.EndsWith(".tmp", source);
                Assert.True(flushed.TryGetValue(source, out long length), $"書き切る前に置き換えた: {source}");
                Assert.Equal(new FileInfo(source).Length, length);
                File.Move(source, target, overwrite: true);
                moved.Add(target);
            },
            stream =>
            {
                stream.Flush(true);
                flushed[stream.Name] = stream.Length;
            });

        ArtSaveResult result = store.Save("stone2", new ArtCanvas(16));

        Assert.True(result.Ok, result.Error);
        Assert.Equal(2, moved.Count);
    }
}
