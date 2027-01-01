using System.IO;
using SandBox.Core;
using Xunit;

namespace Core.Tests;

/// <summary>
/// 解放前の保存が失敗し続けるチャンクは、毎フレーム無制限に再試行しない。
/// 再試行は定期保存と同じ上限（AutosaveRunner.DefaultMaxConsecutiveFailures = 5 回）まで。
/// 上限に達したチャンクは読み込んだまま残す（データを捨てない）。
/// </summary>
public class UnloadSaveRetryCapTests : IDisposable
{
    private readonly string _dir = Path.Combine(Path.GetTempPath(), "sbunloadcap_" + Guid.NewGuid().ToString("N"));
    private readonly BlockRegistry _reg = new();
    private readonly World _world;
    private readonly ushort _stone;

    public UnloadSaveRetryCapTests()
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
    public void Update_UnloadSaveAlwaysFails_ReportsFailureOnlyOnceAcrossFrames()
    {
        // #135: 失敗が続いても、同じ位置の失敗の通知は最初の 1 回だけ（毎フレーム通知しない）。
        var save = new WorldSaveService(_dir, s =>
        {
            if (((FileStream)s).Name.Contains("chunk_0_0")) throw new IOException("injected");
        });
        var mgr = new ChunkManager(_world, new FlatTerrainGenerator(_reg, 8, FlatTestNames.Base), seed: 1, loadRadius: 1,
            save: save, registry: _reg);
        var reported = new List<ChunkPos>();
        mgr.OnSaveFailed += (p, _) => reported.Add(p);
        mgr.Update(new ChunkPos(0, 0), 100);
        _world.SetBlock(new WorldPos(3, 20, 4), _stone);

        for (int frame = 0; frame < AutosaveRunner.DefaultMaxConsecutiveFailures + 3; frame++)
            mgr.Update(new ChunkPos(10, 0), 0);

        Assert.Equal(new[] { new ChunkPos(0, 0) }, reported);
    }

    [Fact]
    public void Update_UnloadSaveAlwaysFails_RetriesAtMostFiveTimesThenKeepsChunkLoaded()
    {
        int attempts = 0;
        // chunk (0,0) への保存は毎回 I/O 例外で失敗する（書き込みの途中で投げる本物の経路）
        var save = new WorldSaveService(_dir, s =>
        {
            if (((FileStream)s).Name.Contains("chunk_0_0"))
            {
                attempts++;
                throw new IOException("injected");
            }
        });
        var mgr = new ChunkManager(_world, new FlatTerrainGenerator(_reg, 8, FlatTestNames.Base), seed: 1, loadRadius: 1,
            save: save, registry: _reg);
        mgr.Update(new ChunkPos(0, 0), 100);
        _world.SetBlock(new WorldPos(3, 20, 4), _stone); // チャンク (0,0) を編集済みにする

        // 中心を遠くへ移したまま上限+1 フレーム回す。(0,0) は範囲外になり続ける
        int cap = AutosaveRunner.DefaultMaxConsecutiveFailures;
        IReadOnlyList<ChunkPos> failed = Array.Empty<ChunkPos>();
        for (int frame = 0; frame < cap + 1; frame++)
            failed = mgr.Update(new ChunkPos(10, 0), 0);

        Assert.Equal(cap, attempts);                                 // 上限を超えて再試行しない
        Assert.Contains(new ChunkPos(0, 0), failed);                 // 失敗として報告は続く（警告は呼び出し側が 1 回出す）
        Assert.NotNull(_world.GetChunk(new ChunkPos(0, 0)));         // 読み込んだまま残す
        Assert.True(_world.GetChunk(new ChunkPos(0, 0))!.SaveDirty); // 編集内容は保持される
    }

    [Fact]
    public void Update_ChunkCleanedByAutosaveAfterCap_RetriesUnloadSaveOnNextEdit()
    {
        int attempts = 0;
        var save = new WorldSaveService(_dir, s =>
        {
            if (((FileStream)s).Name.Contains("chunk_0_0"))
            {
                attempts++;
                throw new IOException("injected");
            }
        });
        var mgr = new ChunkManager(_world, new FlatTerrainGenerator(_reg, 8, FlatTestNames.Base), seed: 1, loadRadius: 1,
            save: save, registry: _reg);
        int cap = AutosaveRunner.DefaultMaxConsecutiveFailures;
        mgr.Update(new ChunkPos(0, 0), 100);
        _world.SetBlock(new WorldPos(3, 20, 4), _stone);

        // (a) 上限まで解放前の保存を失敗させる
        for (int frame = 0; frame < cap + 1; frame++)
            mgr.Update(new ChunkPos(10, 0), 0);
        Assert.Equal(cap, attempts);

        // (b) 定期保存（AutosaveRunner）が成功した状態を再現する。チャンクは読み込まれたまま残る
        _world.GetChunk(new ChunkPos(0, 0))!.SaveDirty = false;

        // (c) 範囲内へ戻して Update する。清潔になったチャンクの連続失敗の記録は消える
        mgr.Update(new ChunkPos(0, 0), 0);

        // (d) 再び編集する
        _world.SetBlock(new WorldPos(5, 20, 5), _stone);

        // (e) 範囲外へ移して解放する。解放前の保存がもう一度試される
        mgr.Update(new ChunkPos(10, 0), 0);
        Assert.Equal(cap + 1, attempts);
    }

    [Fact]
    public void Update_FailingSaveAlone_DoesNotResetCount_StopsAtCap()
    {
        int attempts = 0;
        var save = new WorldSaveService(_dir, s =>
        {
            if (((FileStream)s).Name.Contains("chunk_0_0"))
            {
                attempts++;
                throw new IOException("injected");
            }
        });
        var mgr = new ChunkManager(_world, new FlatTerrainGenerator(_reg, 8, FlatTestNames.Base), seed: 1, loadRadius: 1,
            save: save, registry: _reg);
        int cap = AutosaveRunner.DefaultMaxConsecutiveFailures;
        mgr.Update(new ChunkPos(0, 0), 100);
        _world.SetBlock(new WorldPos(3, 20, 4), _stone);

        // 失敗だけでは連続失敗の数は戻らず、上限に達したら以後は試さない
        for (int frame = 0; frame < cap + 5; frame++)
            mgr.Update(new ChunkPos(10, 0), 0);

        Assert.Equal(cap, attempts);
        Assert.True(_world.GetChunk(new ChunkPos(0, 0))!.SaveDirty);
    }
}
