using SandBox.Core.Art;

namespace Core.Tests;

// Issue #171: 絵の升の数（辺）は保存された絵ファイルの辺から取る。既定の 32 に固定しない。
public class ArtGridCountTests : IDisposable
{
    private readonly string _root;

    public ArtGridCountTests()
    {
        _root = Path.Combine(Path.GetTempPath(), "sandbox-art-171-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(_root);
    }

    public void Dispose()
    {
        if (Directory.Exists(_root))
        {
            Directory.Delete(_root, recursive: true);
        }
    }

    [Theory]
    [InlineData(16)]
    [InlineData(64)]
    public void Load_UsesSavedArtSize_NotDefault(int size)
    {
        var store = new ArtFileStore(_root);
        var canvas = new ArtCanvas(size);
        canvas.Paint(0, 0, new ArtColor(1, 2, 3));
        Assert.True(store.Save("stone", canvas).Ok);

        Assert.True(store.TryLoad("stone", out ArtCanvas? loaded, out string error), error);
        Assert.NotNull(loaded);
        Assert.Equal(size, loaded!.Size);
    }
}
