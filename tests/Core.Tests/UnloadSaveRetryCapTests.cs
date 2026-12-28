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
        var mgr = new ChunkManager(_world, new FlatTerrainGenerator(_reg, 8), seed: 1, loadRadius: 1,
            save: save, registry: _reg);
        mgr.Update(new ChunkPos(0, 0), 100);
        _world.SetBlock(new WorldPos(3, 20, 4), _stone); // チャンク (0,0) を編集済みにする

        // 中心を遠くへ移したまま 6 フレーム回す。(0,0) は範囲外になり続ける
        IReadOnlyList<ChunkPos> failed = Array.Empty<ChunkPos>();
        for (int frame = 0; frame < 6; frame++)
            failed = mgr.Update(new ChunkPos(10, 0), 0);

        Assert.Equal(5, attempts);                                   // 上限を超えて再試行しない
        Assert.Contains(new ChunkPos(0, 0), failed);                 // 失敗として報告は続く（警告は呼び出し側が 1 回出す）
        Assert.NotNull(_world.GetChunk(new ChunkPos(0, 0)));         // 読み込んだまま残す
        Assert.True(_world.GetChunk(new ChunkPos(0, 0))!.SaveDirty); // 編集内容は保持される
    }
}
