using SandBox.Core;
using Xunit;

namespace Core.Tests;

// Issue #110: 名前が未登録のブロック（mod の欠落など）を含むチャンクは、読み込み時に空気になり、
// そのまま保存すると元のブロックが空気で上書きされて消える。
// 再現: 石を含むチャンクを保存 → 石が未登録の環境で読み込み・保存 → 石が登録された環境で読み直すと石が残っているはず。
public class SaveAirRegressionTests : IDisposable
{
    private readonly string _dir = Path.Combine(Path.GetTempPath(), "save_air_110_" + Guid.NewGuid().ToString("N"));

    public void Dispose()
    {
        if (Directory.Exists(_dir)) Directory.Delete(_dir, true);
    }

    [Fact]
    public void BlockMissingOnLoad_IsNotReplacedWithAirBySave()
    {
        var fullReg = new BlockRegistry();
        fullReg.Register(new BlockDefinition("base:stone", true, new Color32(128, 128, 128)));
        var stoneId = fullReg.IdOf("base:stone");
        var pos = new ChunkPos(0, 0);

        // 1. 石を含むチャンクを保存する（正常な環境）
        var chunk = new Chunk(pos);
        chunk.Set(1, 1, 1, stoneId);
        new WorldSaveService(_dir).SaveChunk(chunk, fullReg);

        // 2. 石が未登録の環境（mod 欠落を模す）で読み込み、そのまま保存する
        var missingReg = new BlockRegistry(); // base:stone は未登録
        var service = new WorldSaveService(_dir);
        var loaded = service.LoadChunk(pos, missingReg);
        Assert.False(loaded.Corrupt);
        Assert.NotNull(loaded.Chunk);
        service.SaveChunk(loaded.Chunk!, missingReg);

        // 3. 石が登録された環境で読み直す。石が残っているはず
        var reloaded = new WorldSaveService(_dir).LoadChunk(pos, fullReg);
        Assert.NotNull(reloaded.Chunk);
        Assert.Equal(stoneId, reloaded.Chunk!.Get(1, 1, 1));
    }
}
