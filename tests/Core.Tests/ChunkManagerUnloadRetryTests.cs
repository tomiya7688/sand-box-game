using SandBox.Core;
using Xunit;

namespace Core.Tests;

/// <summary>Issue #135: 解放前の保存が失敗したチャンクは、残ったまま次の Update で保存を再試行する。</summary>
public class ChunkManagerUnloadRetryTests : IDisposable
{
    private readonly string _dir = Path.Combine(Path.GetTempPath(), "sbretry_" + Guid.NewGuid().ToString("N"));

    public void Dispose()
    {
        if (Directory.Exists(_dir)) Directory.Delete(_dir, true);
    }

    [Fact]
    public void Unload_SaveFailure_KeepsChunk_AndRetriesSaveOnEachUpdate()
    {
        var reg = new BlockRegistry();
        var stone = reg.Register(new BlockDefinition("base:stone", true, new Color32(128, 128, 128)));
        reg.Register(new BlockDefinition("base:dirt", true, new Color32(134, 96, 67)));
        reg.Register(new BlockDefinition("base:grass", true, new Color32(0, 200, 0)));
        var world = new World(reg);

        // chunk_0_0 の書込みだけ IOException で失敗させ、保存を試みた回数を数える
        int attempts = 0;
        var save = new WorldSaveService(_dir, s =>
        {
            if (((FileStream)s).Name.Contains("chunk_0_0"))
            {
                attempts++;
                throw new IOException("injected");
            }
        });
        var mgr = new ChunkManager(world, new FlatTerrainGenerator(reg, 8), seed: 1, loadRadius: 1,
            save: save, registry: reg);
        mgr.Update(new ChunkPos(0, 0), 100);
        world.SetBlock(new WorldPos(3, 20, 4), stone);

        // 1 回目の解放: 保存が失敗するので chunk は残り、失敗一覧に入る。保存は 1 回だけ試みられる
        var failed1 = mgr.Update(new ChunkPos(5, 0), 0);
        Assert.Equal(new[] { new ChunkPos(0, 0) }, failed1);
        Assert.NotNull(world.GetChunk(new ChunkPos(0, 0)));
        Assert.True(world.GetChunk(new ChunkPos(0, 0))!.SaveDirty);
        Assert.Equal(1, attempts);

        // 2 回目の Update（同じ位置）: 残っている chunk の保存が再試行される（現在の実装では毎回の Update で 1 回ずつ）
        var failed2 = mgr.Update(new ChunkPos(5, 0), 0);
        Assert.Equal(new[] { new ChunkPos(0, 0) }, failed2);
        Assert.NotNull(world.GetChunk(new ChunkPos(0, 0)));
        Assert.Equal(2, attempts);
    }
}
