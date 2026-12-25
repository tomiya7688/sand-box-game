using SandBox.Core;
using Xunit;

namespace Core.Tests;

// Issue #110: 読込時に未登録のブロック名が空気になったチャンクは、保存で元のバイト列を空気で書き換えない。
// 元のデータは退避されないので、保存を拒否してファイルを変えない（#143 と同じ扱い）。
public class UnknownBlockChunkSaveTests : IDisposable
{
    private const string GoneName = "mod:gone";
    private readonly string _dir = Path.Combine(Path.GetTempPath(), "sbunknown_" + Guid.NewGuid().ToString("N"));

    public void Dispose()
    {
        if (Directory.Exists(_dir)) Directory.Delete(_dir, true);
    }

    [Fact]
    public void UnregisteredOnLoad_SaveIsRefused_AndFileIsUnchanged()
    {
        // 保存時には mod:gone があり、読込側の登録には無い
        var saveReg = new BlockRegistry();
        var gone = saveReg.Register(new BlockDefinition(GoneName, true, default));
        var pos = new ChunkPos(0, 0);
        var seed = new Chunk(pos);
        seed.Set(1, 2, 3, gone);
        var save = new WorldSaveService(_dir);
        save.SaveChunk(seed, saveReg);
        var path = Path.Combine(_dir, "chunk_0_0.sbch");
        var before = File.ReadAllBytes(path);

        var loadReg = new BlockRegistry();
        var loaded = save.LoadChunk(pos, loadReg);
        Assert.NotNull(loaded.Chunk);
        Assert.Equal((ushort)0, loaded.Chunk!.Get(1, 2, 3));

        // 空気になったセルを含むチャンクは保存を拒否する（例外）
        Assert.Throws<IOException>(() => save.SaveChunk(loaded.Chunk, loadReg));
        // 元のファイルは変えていない（退避なしに空気で上書きしない）
        Assert.Equal(before, File.ReadAllBytes(path));
    }

    [Fact]
    public void RegisteredOnLoad_SaveStillWorks()
    {
        // 対照: 未登録の名前が無いチャンクは、従来どおり保存できる
        var reg = new BlockRegistry();
        var stone = reg.Register(new BlockDefinition("base:stone", true, default));
        var pos = new ChunkPos(0, 0);
        var chunk = new Chunk(pos);
        chunk.Set(1, 2, 3, stone);
        var save = new WorldSaveService(_dir);
        save.SaveChunk(chunk, reg);

        var loaded = save.LoadChunk(pos, reg);
        Assert.False(loaded.Chunk!.ReadOnly);
        save.SaveChunk(loaded.Chunk, reg);
    }
}
