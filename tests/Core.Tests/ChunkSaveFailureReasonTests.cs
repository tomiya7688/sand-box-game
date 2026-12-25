using System.IO;
using SandBox.Core;
using Xunit;

namespace Core.Tests;

/// <summary>
/// #371: チャンクの保存で例外が出たとき、ChunkManager は例外を捨てて位置だけ返していた。
/// 呼び出し側が原因（例外の型と文）を受け取れるよう、失敗ごとに OnSaveFailed で伝える。
/// </summary>
public class ChunkSaveFailureReasonTests : IDisposable
{
    private readonly string _dir = Path.Combine(Path.GetTempPath(), "sbsavereason371_" + Guid.NewGuid().ToString("N"));
    private readonly BlockRegistry _reg = new();
    private readonly World _world;
    private readonly ushort _stone;

    public ChunkSaveFailureReasonTests()
    {
        Directory.CreateDirectory(_dir);
        _stone = _reg.Register(new BlockDefinition("base:stone", true, new Color32(128, 128, 128)));
        _reg.Register(new BlockDefinition("base:dirt", true, new Color32(134, 96, 67)));
        _reg.Register(new BlockDefinition("base:grass", true, new Color32(0, 200, 0)));
        _world = new World(_reg);
    }

    public void Dispose()
    {
        try { Directory.Delete(_dir, recursive: true); } catch (IOException) { } catch (UnauthorizedAccessException) { }
    }

    [Fact]
    public void SaveDirtyChunks_Failure_ReportsPositionAndCause()
    {
        var save = new WorldSaveService(_dir, s =>
        {
            if (((FileStream)s).Name.Contains("chunk_0_0")) throw new InvalidOperationException("injected-371");
        });
        var mgr = new ChunkManager(_world, new FlatTerrainGenerator(_reg, 8), seed: 1, loadRadius: 1,
            save: save, registry: _reg);
        mgr.Update(new ChunkPos(0, 0), 100);
        _world.SetBlock(new WorldPos(3, 20, 4), _stone); // (0,0) は保存に失敗する

        var reported = new List<(ChunkPos Pos, Exception Error)>();
        mgr.OnSaveFailed += (pos, e) => reported.Add((pos, e));

        var failed = mgr.SaveDirtyChunks(save, _reg);

        Assert.Contains(new ChunkPos(0, 0), failed);
        var one = Assert.Single(reported);
        Assert.Equal(new ChunkPos(0, 0), one.Pos);
        var inner = Assert.IsType<InvalidOperationException>(one.Error);
        Assert.Equal("injected-371", inner.Message);
    }

    [Fact]
    public void Update_UnloadSaveFailure_ReportsCause()
    {
        var save = new WorldSaveService(_dir, s =>
        {
            if (((FileStream)s).Name.Contains("chunk_0_0")) throw new InvalidOperationException("injected-371");
        });
        var mgr = new ChunkManager(_world, new FlatTerrainGenerator(_reg, 8), seed: 1, loadRadius: 1,
            save: save, registry: _reg);
        mgr.Update(new ChunkPos(0, 0), 100);
        _world.SetBlock(new WorldPos(3, 20, 4), _stone);

        var reported = new List<(ChunkPos Pos, Exception Error)>();
        mgr.OnSaveFailed += (pos, e) => reported.Add((pos, e));

        var failed = mgr.Update(new ChunkPos(10, 0), 0);

        Assert.Contains(new ChunkPos(0, 0), failed);
        var one = Assert.Single(reported);
        Assert.Equal(new ChunkPos(0, 0), one.Pos);
        Assert.IsType<InvalidOperationException>(one.Error);
    }

    [Fact]
    public void Failure_IsReportedOncePerPosition_UntilSaveSucceeds()
    {
        bool fail = true;
        var save = new WorldSaveService(_dir, s =>
        {
            if (fail && ((FileStream)s).Name.Contains("chunk_0_0")) throw new InvalidOperationException("injected-371");
        });
        var mgr = new ChunkManager(_world, new FlatTerrainGenerator(_reg, 8), seed: 1, loadRadius: 1,
            save: save, registry: _reg);
        mgr.Update(new ChunkPos(0, 0), 100);
        _world.SetBlock(new WorldPos(3, 20, 4), _stone);

        int reported = 0;
        mgr.OnSaveFailed += (_, _) => reported++;

        // 解放前の保存は毎フレーム再試行されるが、通知は 1 回だけ。定期保存でも重ねない
        for (int i = 0; i < 5; i++) Assert.Contains(new ChunkPos(0, 0), mgr.Update(new ChunkPos(10, 0), 0));
        Assert.Contains(new ChunkPos(0, 0), mgr.SaveDirtyChunks(save, _reg));
        Assert.Equal(1, reported);

        // 一度保存できたら忘れ、次の失敗はまた通知する
        fail = false;
        Assert.Empty(mgr.SaveDirtyChunks(save, _reg));
        _world.SetBlock(new WorldPos(3, 21, 4), _stone);
        fail = true;
        mgr.SaveDirtyChunks(save, _reg);
        mgr.SaveDirtyChunks(save, _reg);
        Assert.Equal(2, reported);
    }

    [Fact]
    public void RemovedChunk_ClearsItsSaveFailureRecord_NewFailureIsReported()
    {
        var save = new WorldSaveService(_dir, s =>
        {
            if (((FileStream)s).Name.Contains("chunk_0_0")) throw new InvalidOperationException("injected-371");
        });
        var mgr = new ChunkManager(_world, new FlatTerrainGenerator(_reg, 8), seed: 1, loadRadius: 1,
            save: save, registry: _reg);
        mgr.Update(new ChunkPos(0, 0), 100);
        _world.SetBlock(new WorldPos(3, 20, 4), _stone);

        int reported = 0;
        mgr.OnSaveFailed += (_, _) => reported++;
        Assert.Contains(new ChunkPos(0, 0), mgr.SaveDirtyChunks(save, _reg));
        Assert.Equal(1, reported);

        // 失敗中のチャンクを ChunkManager の解放を経由せずに World から外す
        Assert.True(_world.RemoveChunk(new ChunkPos(0, 0)));

        // 同じ位置を読み直して編集し、再び保存が失敗したら、それは新しい失敗なので通知される
        mgr.Update(new ChunkPos(0, 0), 100);
        _world.SetBlock(new WorldPos(3, 20, 4), _stone);
        Assert.Contains(new ChunkPos(0, 0), mgr.SaveDirtyChunks(save, _reg));
        Assert.Equal(2, reported);
    }
}
