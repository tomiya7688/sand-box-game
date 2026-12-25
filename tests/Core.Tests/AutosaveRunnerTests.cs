using SandBox.Core;
using Xunit;

namespace Core.Tests;

public class AutosaveRunnerTests : IDisposable
{
    private readonly string _dir = Path.Combine(Path.GetTempPath(), "autosave_" + Guid.NewGuid().ToString("N"));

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
    public void OneFailure_ShowsOneLineMessageNamingTheChunk()
    {
        var (reg, world, _, bad) = TwoChunks();
        var result = new AutosaveRunner().Run(world, new WorldSaveService(_dir), reg, int.MaxValue);
        Assert.Equal(new[] { bad.Pos }, result.Failed.ToArray());
        Assert.NotNull(result.Message);
        Assert.Contains(bad.Pos.ToString(), result.Message);
        Assert.Contains("保存に失敗", result.Message);
        Assert.Contains("次回再試行", result.Message);
    }

    [Fact]
    public void AllSaved_HasNoMessage()
    {
        var (reg, world, _, bad) = TwoChunks();
        bad.SetBehaviorState(0, 0, 0, new BlockBehaviorState("ok", 0, false, 0));
        var result = new AutosaveRunner().Run(world, new WorldSaveService(_dir), reg, int.MaxValue);
        Assert.Empty(result.Failed);
        Assert.Null(result.Message);
    }
}
