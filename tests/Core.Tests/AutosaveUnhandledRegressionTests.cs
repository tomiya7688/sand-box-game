using SandBox.Core;
using Xunit;

namespace Core.Tests;

// #172: AutosaveRunner は IOException / UnauthorizedAccessException / ArgumentException 以外の例外を捕まえず、
// Tick から外へ逃がしてしまう。ここでは保存中に InvalidOperationException を投げさせて再現する。
public class AutosaveUnhandledRegressionTests : IDisposable
{
    private readonly string _dir = Path.Combine(Path.GetTempPath(), "autosave_unhandled_" + Guid.NewGuid().ToString("N"));

    public void Dispose()
    {
        if (Directory.Exists(_dir)) Directory.Delete(_dir, true);
    }

    [Fact]
    public void UnlistedExceptionDuringSave_DoesNotEscapeTick()
    {
        var reg = new BlockRegistry();
        reg.Register(new BlockDefinition("base:stone", true, new Color32(1, 1, 1)));
        var world = new World(reg);
        var chunk = new Chunk(new ChunkPos(0, 0));
        world.AddChunk(chunk);
        chunk.SaveDirty = true;

        // 書き込みの途中で、リストに無い型の例外を投げさせる
        var save = new WorldSaveService(_dir, _ => throw new InvalidOperationException("テスト用: 想定外の例外"));

        AutosaveResult? result = null;
        var ex = Record.Exception(() => result = new AutosaveRunner().Run(world, save, reg, int.MaxValue));

        Assert.Null(ex);
        // 想定外の例外は内部エラーの区分に出る（#379）
        var warning = Assert.Single(result!.InternalErrors);
        Assert.Contains("テスト用: 想定外の例外", warning);
    }
}
