using System.IO;
using SandBox.Core;
using Xunit;

namespace Core.Tests;

/// <summary>
/// #371: 保存の例外処理は、保存の I/O 失敗（IOException / UnauthorizedAccessException）だけを
/// 失敗として一覧に返す。それ以外（プログラムのバグ）は握りつぶさず、呼び出し側へ伝える。
/// 例外は writeHook から投げ、保存の本物の経路を通す。
/// </summary>
public class ChunkManagerSaveErrorScopeTests : IDisposable
{
    private readonly string _dir = Path.Combine(Path.GetTempPath(), "sbsaveerr371_" + Guid.NewGuid().ToString("N"));
    private readonly BlockRegistry _reg = new();
    private readonly World _world;
    private readonly ushort _stone;

    public ChunkManagerSaveErrorScopeTests()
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

    private WorldSaveService SaveThrowing(Exception ex) => new WorldSaveService(_dir, s =>
    {
        if (((FileStream)s).Name.Contains("chunk_0_0")) throw ex;
    });

    [Fact]
    public void Update_ProgrammingError_PropagatesInsteadOfBeingSilent()
    {
        var save = SaveThrowing(new InvalidOperationException("bug"));
        var mgr = new ChunkManager(_world, new FlatTerrainGenerator(_reg, 8), seed: 1, loadRadius: 1,
            save: save, registry: _reg);
        mgr.Update(new ChunkPos(0, 0), 100);
        _world.SetBlock(new WorldPos(3, 20, 4), _stone);

        Assert.Throws<InvalidOperationException>(() => mgr.Update(new ChunkPos(10, 0), 0));
    }

    [Fact]
    public void SaveDirtyChunks_ProgrammingError_PropagatesInsteadOfBeingSilent()
    {
        var save = SaveThrowing(new InvalidOperationException("bug"));
        var mgr = new ChunkManager(_world, new FlatTerrainGenerator(_reg, 8), seed: 1, loadRadius: 1,
            save: save, registry: _reg);
        mgr.Update(new ChunkPos(0, 0), 100);
        _world.SetBlock(new WorldPos(3, 20, 4), _stone);

        Assert.Throws<InvalidOperationException>(() => mgr.SaveDirtyChunks(save, _reg));
    }

    // シリアライザが検出するプログラムのバグ（未登録のブロック ID）。ArgumentOutOfRangeException のまま伝わる
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void UnregisteredBlockId_PropagatesInsteadOfBeingSaveFailure(bool unload)
    {
        var save = new WorldSaveService(_dir);
        var mgr = new ChunkManager(_world, new FlatTerrainGenerator(_reg, 8), seed: 1, loadRadius: 1,
            save: save, registry: _reg);
        mgr.Update(new ChunkPos(0, 0), 100);
        _world.SetBlock(new WorldPos(3, 20, 4), _stone);
        _world.GetChunk(new ChunkPos(0, 0))!.Set(3, 21, 4, 999);

        Assert.Throws<ArgumentOutOfRangeException>(() =>
        {
            if (unload) mgr.Update(new ChunkPos(10, 0), 0);
            else mgr.SaveDirtyChunks(save, _reg);
        });
    }

    [Fact]
    public void SaveDirtyChunks_IOError_IsReturnedAsFailure()
    {
        var save = SaveThrowing(new IOException("disk"));
        var mgr = new ChunkManager(_world, new FlatTerrainGenerator(_reg, 8), seed: 1, loadRadius: 1,
            save: save, registry: _reg);
        mgr.Update(new ChunkPos(0, 0), 100);
        _world.SetBlock(new WorldPos(3, 20, 4), _stone);

        var failed = mgr.SaveDirtyChunks(save, _reg);

        Assert.Contains(new ChunkPos(0, 0), failed);
    }
}
