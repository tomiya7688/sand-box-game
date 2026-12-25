using SandBox.Core;
using Xunit;

namespace Core.Tests;

// 保存が止まっている（復旧待ち）間に、底を壊そうとしても保存の案内を差し替えないことを確かめる
public class WorldFloorSaveRefusedTests
{
    private const string Reason = "復旧待ち";

    [Fact]
    public void BreakingLockedFloor_WhileSaveRefused_StaysClean()
    {
        var registry = new BlockRegistry();
        var stone = registry.Register(new BlockDefinition("test:stone", true, new Color32(128, 128, 128)));
        var world = new World(registry);
        var chunk = new Chunk(new ChunkPos(0, 0));
        world.AddChunk(chunk);
        world.SetBlock(new WorldPos(0, 0, 0), stone);
        world.SetBlock(new WorldPos(0, 1, 0), stone);
        world.ProtectFloor = true;
        // 保存済みの状態にしてから、底だけを壊そうとする
        chunk.SaveDirty = false;

        var save = new WorldSaveService(Path.Combine(Path.GetTempPath(), "sandbox-floor-test-" + Guid.NewGuid()))
        {
            SaveRefusedReason = Reason,
        };
        var runner = new AutosaveRunner();

        world.SetBlock(new WorldPos(0, 0, 0), 0);

        Assert.False(chunk.SaveDirty);
        var idle = runner.Run(world, save, registry, 10);
        Assert.Null(idle.Message);
        Assert.Equal(Reason, save.SaveRefusedReason);

        // 対照: 底の上（y=1）を壊すと変更が入り、保存停止の案内が出る
        world.SetBlock(new WorldPos(0, 1, 0), 0);
        Assert.True(chunk.SaveDirty);
        var dirty = runner.Run(world, save, registry, 10);
        Assert.Equal(Reason, dirty.Message);
        Assert.Equal(Reason, save.SaveRefusedReason);
    }
}
