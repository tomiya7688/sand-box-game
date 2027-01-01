using SandBox.Core;
using Xunit;

namespace Core.Tests;

// Issue #146: 一時ファイルをディスクまで書き切る前に置き換えると、電源断で world.json が空や途中までになる。
// 実際の電源断は起こせないので、書き切る時点で正式な名前がまだ置き換わっていないことを確かめる。
public class WorldInfoAtomicSaveTests : IDisposable
{
    private readonly string _dir = Path.Combine(Path.GetTempPath(), "sbtmp146_" + Guid.NewGuid().ToString("N"));

    public void Dispose()
    {
        if (Directory.Exists(_dir)) Directory.Delete(_dir, recursive: true);
    }

    [Fact]
    public void Save_FlushesTemporaryFileToDiskBeforeMovingItIntoPlace()
    {
        var path = Path.Combine(_dir, "world.json");
        var flushed = 0;

        var result = WorldInfoStore.Save(path, new WorldInfo(42, 1, 2, 3, 100), stream =>
        {
            Assert.EndsWith(".tmp", stream.Name);
            Assert.False(File.Exists(path), "書き切る前に置き換えた");
            Assert.True(stream.Length > 0);
            stream.Flush(true);
            flushed++;
        });

        Assert.True(result.Ok, result.Error);
        Assert.Equal(1, flushed);
        Assert.Equal(new WorldInfo(42, 1, 2, 3, 100), WorldInfoStore.Load(path).Info);
    }
}
