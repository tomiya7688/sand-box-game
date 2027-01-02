using SandBox.Core;
using Xunit;

namespace Core.Tests;

// Issue #71 項目 2: 退避するバイト列と読めないチャンクの記録は保存と読み込みで共有するので、同じサービスの操作は 1 つずつ実行する。
// 競合そのものは再現が不安定なので、保存の途中で別のスレッドの操作が始まらないことを確かめる。
public class WorldSaveServiceLockTests : IDisposable
{
    private readonly string _dir = Path.Combine(Path.GetTempPath(), "sbtmp71lock_" + Guid.NewGuid().ToString("N"));

    public void Dispose()
    {
        if (Directory.Exists(_dir)) Directory.Delete(_dir, recursive: true);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void OtherThreadWaitsWhileSaveIsInProgress(bool otherSaves)
    {
        var reg = new BlockRegistry();
        WorldSaveService save = null!;
        Thread? other = null;
        var finishedDuringSave = false;
        Exception? failure = null;
        save = new WorldSaveService(_dir, _ =>
        {
            if (other != null) return;
            other = new Thread(() =>
            {
                try
                {
                    if (otherSaves) save.SaveChunk(new Chunk(new ChunkPos(1, 0)), reg);
                    else save.LoadChunk(new ChunkPos(1, 0), reg);
                }
                catch (Exception e) { failure = e; }
            });
            other.Start();
            finishedDuringSave = other.Join(TimeSpan.FromMilliseconds(500));
        });

        save.SaveChunk(new Chunk(new ChunkPos(0, 0)), reg);

        Assert.True(other!.Join(TimeSpan.FromSeconds(10)));
        Assert.Null(failure);
        Assert.False(finishedDuringSave, "保存の途中で別のスレッドの操作が進んだ");
    }
}
