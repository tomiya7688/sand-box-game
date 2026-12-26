using SandBox.Core;
using Xunit;

namespace Core.Tests;

/// <summary>
/// 定期保存1回で保存するチャンク数は上限で止まり、残りは Pending として次回へ持ち越される。
/// 大きいワールドでも一度に全部を保存しないための振る舞いを固定する（Main の定期保存は maxChunks に上限を渡す）。
/// </summary>
public class PeriodicSavePatrolTests : IDisposable
{
    private readonly string _dir = Path.Combine(Path.GetTempPath(), "periodic_save_patrol_" + Guid.NewGuid().ToString("N"));

    public void Dispose()
    {
        if (Directory.Exists(_dir)) Directory.Delete(_dir, true);
    }

    [Fact]
    public void PeriodicCall_SavesAtMostCapChunks_AndCarriesRestAsPending()
    {
        const int cap = 16;
        const int total = 40;
        var reg = new BlockRegistry();
        reg.Register(new BlockDefinition("base:stone", true, new Color32(128, 128, 128)));
        var world = new World(reg);
        for (int i = 0; i < total; i++)
            world.AddChunk(new Chunk(new ChunkPos(i, 0)) { SaveDirty = true });
        var save = new WorldSaveService(_dir);
        var runner = new AutosaveRunner();

        var result = runner.Run(world, save, reg, cap);

        int dirtyAfter = world.LoadedChunks.Count(c => c.SaveDirty);
        Assert.Equal(total - cap, dirtyAfter);
        Assert.Equal(total - cap, result.Pending);
        Assert.Empty(result.Failed);
    }

    [Fact]
    public void PendingChunks_AreSavedOnNextCall()
    {
        const int cap = 16;
        const int total = 40;
        var reg = new BlockRegistry();
        reg.Register(new BlockDefinition("base:stone", true, new Color32(128, 128, 128)));
        var world = new World(reg);
        for (int i = 0; i < total; i++)
            world.AddChunk(new Chunk(new ChunkPos(i, 0)) { SaveDirty = true });
        var save = new WorldSaveService(_dir);
        var runner = new AutosaveRunner();

        runner.Run(world, save, reg, cap);
        int dirtyBefore = world.LoadedChunks.Count(c => c.SaveDirty);
        Assert.Equal(total - cap, dirtyBefore);

        var second = runner.Run(world, save, reg, cap);

        int dirtyAfter = world.LoadedChunks.Count(c => c.SaveDirty);
        // 次の呼び出しで、持ち越した分のうち上限までが保存される
        Assert.Equal(Math.Min(cap, dirtyBefore), dirtyBefore - dirtyAfter);
        Assert.Equal(dirtyBefore - Math.Min(cap, dirtyBefore), dirtyAfter);
        Assert.Equal(dirtyAfter, second.Pending);
    }
}
