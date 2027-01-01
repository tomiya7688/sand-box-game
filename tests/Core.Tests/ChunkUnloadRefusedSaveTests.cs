using System.IO;
using SandBox.Core;
using Xunit;

namespace Core.Tests;

/// <summary>
/// #404 (1): world.json が無いなどで保存が拒否（SaveRefusedReason）されている間に、編集済みチャンクが
/// 範囲外になっても、解放せず読み込んだまま残す（データを捨てない）。失敗した位置は一覧で返す。
/// 保存の拒否は本物の経路（SaveChunk の例外）を通す。
/// </summary>
public class ChunkUnloadRefusedSaveTests : IDisposable
{
    private readonly string _dir = Path.Combine(Path.GetTempPath(), "sbunload404_" + Guid.NewGuid().ToString("N"));
    private readonly BlockRegistry _reg = new();
    private readonly World _world;
    private readonly ushort _stone;

    public ChunkUnloadRefusedSaveTests()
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
    public void Update_RefusedSave_KeepsDirtyChunkLoaded_AndReportsPosition()
    {
        var save = new WorldSaveService(_dir) { SaveRefusedReason = "world.json が無いため保存を止めている" };
        var mgr = new ChunkManager(_world, new FlatTerrainGenerator(_reg, 8, FlatTestNames.Base), seed: 1, loadRadius: 1,
            save: save, registry: _reg);
        mgr.Update(new ChunkPos(0, 0), 100);
        _world.SetBlock(new WorldPos(3, 20, 4), _stone); // チャンク (0,0) を編集済みにする
        var unloaded = new List<ChunkPos>();
        mgr.OnUnloading += c => unloaded.Add(c.Pos);

        // 中心を遠くへ移す。(0,0) は範囲外だが保存が拒否されるので解放しない
        var failed = mgr.Update(new ChunkPos(10, 0), 0);

        Assert.Contains(new ChunkPos(0, 0), failed);
        var kept = _world.GetChunk(new ChunkPos(0, 0));
        Assert.NotNull(kept);                       // データを捨てず、読み込んだまま残す
        Assert.True(kept!.SaveDirty);               // 保存できていないので SaveDirty は下りない
        Assert.Equal(_stone, _world.GetBlock(new WorldPos(3, 20, 4)));  // 編集内容は変わらない
        Assert.DoesNotContain(new ChunkPos(0, 0), unloaded); // 編集済みのチャンクは解放のイベントを受けない
        Assert.Equal(8, unloaded.Count);            // 編集していない周囲の 8 チャンクは通常どおり解放される

        // 次の Update でも同じく残り、失敗として再度報告される（拒否が続く間は保存を偽らない）
        var failedAgain = mgr.Update(new ChunkPos(10, 0), 0);
        Assert.Contains(new ChunkPos(0, 0), failedAgain);
        Assert.True(_world.GetChunk(new ChunkPos(0, 0))!.SaveDirty);
        Assert.False(File.Exists(Path.Combine(_dir, "chunk_0_0.sbch")));
    }
}
