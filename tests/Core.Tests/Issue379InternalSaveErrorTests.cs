using SandBox.Core;
using Xunit;

namespace Core.Tests;

// Issue #379: 保存の内部エラー（プログラムの不具合）は、保存を続けつつ、ディスクなどの失敗の警告とは別の区分で出す。
public class Issue379InternalSaveErrorTests : IDisposable
{
    private readonly string _dir = Path.Combine(Path.GetTempPath(), "issue379-" + Guid.NewGuid().ToString("N"));

    public void Dispose()
    {
        if (Directory.Exists(_dir)) Directory.Delete(_dir, true);
    }

    [Fact]
    public void UnregisteredId_IsReportedAsInternalError_AndOtherChunksAreSaved()
    {
        var reg = new BlockRegistry();
        var stone = reg.Register(new BlockDefinition("base:stone", true, default));
        var world = new World(reg);
        var broken = new Chunk(new ChunkPos(0, 0));
        broken.Set(1, 1, 1, 999);
        broken.SaveDirty = true;
        var good = new Chunk(new ChunkPos(1, 0));
        good.Set(1, 1, 1, stone);
        good.SaveDirty = true;
        world.AddChunk(broken);
        world.AddChunk(good);

        var result = new AutosaveRunner().Run(world, new WorldSaveService(_dir), reg, 10);

        Assert.Equal(new ChunkPos(0, 0), Assert.Single(result.Failed));
        Assert.False(good.SaveDirty);
        Assert.Contains("ArgumentOutOfRangeException", Assert.Single(result.InternalErrors));
        Assert.Empty(result.Warnings);
        Assert.Contains("内部エラー", result.Message);
    }
}
