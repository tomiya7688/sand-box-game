using System.IO;
using SandBox.Core;
using Xunit;

namespace Core.Tests;

/// <summary>
/// #371: 保存の例外処理が全例外を黙って捕まえていた。保存の I/O 例外（IOException /
/// UnauthorizedAccessException）だけを失敗として扱い、それ以外（プログラムのバグ）は握りつぶさず伝える。
/// </summary>
public class ChunkSaveProgrammingErrorTests : IDisposable
{
    private readonly string _dir = Path.Combine(Path.GetTempPath(), "sbprogerr371_" + Guid.NewGuid().ToString("N"));
    private readonly BlockRegistry _reg = new();
    private readonly World _world;
    private readonly ushort _stone;

    public ChunkSaveProgrammingErrorTests()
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

    private WorldSaveService ProgrammingErrorSave() => new WorldSaveService(_dir, s =>
    {
        if (((FileStream)s).Name.Contains("chunk_0_0")) throw new InvalidOperationException("programming-371");
    });

    [Fact]
    public void Update_ProgrammingSaveError_Propagates_NotSwallowed()
    {
        var save = ProgrammingErrorSave();
        var mgr = new ChunkManager(_world, new FlatTerrainGenerator(_reg, 8, FlatTestNames.Base), seed: 1, loadRadius: 1,
            save: save, registry: _reg);
        mgr.Update(new ChunkPos(0, 0), 100);
        _world.SetBlock(new WorldPos(3, 20, 4), _stone);

        // バグは黙って失敗扱いにせず、呼び出し側へ例外として伝える
        var ex = Assert.Throws<InvalidOperationException>(() => mgr.Update(new ChunkPos(10, 0), 0));
        Assert.Equal("programming-371", ex.Message);
    }

    [Fact]
    public void SaveDirtyChunks_ProgrammingSaveError_Propagates_NotSwallowed()
    {
        var save = ProgrammingErrorSave();
        var mgr = new ChunkManager(_world, new FlatTerrainGenerator(_reg, 8, FlatTestNames.Base), seed: 1, loadRadius: 1,
            save: save, registry: _reg);
        mgr.Update(new ChunkPos(0, 0), 100);
        _world.SetBlock(new WorldPos(3, 20, 4), _stone);

        var ex = Assert.Throws<InvalidOperationException>(() => mgr.SaveDirtyChunks(save, _reg));
        Assert.Equal("programming-371", ex.Message);
    }
}
