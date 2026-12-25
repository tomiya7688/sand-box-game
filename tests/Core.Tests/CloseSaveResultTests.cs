using SandBox.Core;
using Xunit;

namespace Core.Tests;

// Issue #125: 終了時（retryGaveUp = true）の全件保存で、失敗したチャンクが戻り値に残ること
public class CloseSaveResultTests : IDisposable
{
    private readonly string _dir = Path.Combine(Path.GetTempPath(), "closesave_" + Guid.NewGuid().ToString("N"));

    public void Dispose()
    {
        if (Directory.Exists(_dir)) Directory.Delete(_dir, true);
    }

    // 保存で必ず失敗するチャンク（状態名が上限を超える）と、成功するチャンクを作る
    private static (BlockRegistry reg, World world, Chunk good, Chunk bad) TwoChunks()
    {
        var reg = new BlockRegistry();
        reg.Register(new BlockDefinition("base:stone", true, new Color32(1, 1, 1)));
        var world = new World(reg);
        var bad = new Chunk(new ChunkPos(0, 0));
        var good = new Chunk(new ChunkPos(1, 0));
        world.AddChunk(bad);
        world.AddChunk(good);
        bad.SetBehaviorState(0, 0, 0, new BlockBehaviorState(new string('a', BehaviorDefinition.MaxStateNameBytes + 1), 0, false, 0));
        bad.SaveDirty = true;
        good.SaveDirty = true;
        return (reg, world, good, bad);
    }

    [Fact]
    public void CloseSave_FailedChunk_AppearsInReturnedResult()
    {
        var (reg, world, _, bad) = TwoChunks();
        var result = new AutosaveRunner().Run(world, new WorldSaveService(_dir), reg, int.MaxValue, retryGaveUp: true);

        Assert.Contains(bad.Pos, result.Failed);
        Assert.Single(result.Failed);
        Assert.NotNull(result.Message);
        Assert.Contains(bad.Pos.ToString(), result.Message);
        Assert.Contains("終了時の保存に失敗した", result.Message);
    }

    [Fact]
    public void CloseSave_FailedChunk_IsRecordedAsWarning()
    {
        var (reg, world, _, bad) = TwoChunks();
        var result = new AutosaveRunner().Run(world, new WorldSaveService(_dir), reg, int.MaxValue, retryGaveUp: true);

        Assert.Contains(result.Warnings, w => w.Contains(bad.Pos.ToString()));
    }
}
