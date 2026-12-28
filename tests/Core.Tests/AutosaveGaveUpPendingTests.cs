using SandBox.Core;
using Xunit;

namespace Core.Tests;

// Issue #495: 保存を諦めたチャンクは、今回の定期保存で試さないと決めたものなので Pending（次回へ持ち越し）に数えない。
// 数えると Pending > 0 が残り、定期保存が上限無しになる（Main の _savePending）。
public class AutosaveGaveUpPendingTests : IDisposable
{
    private readonly string _dir = Path.Combine(Path.GetTempPath(), "autosave_gaveup_pending_" + Guid.NewGuid().ToString("N"));

    public void Dispose()
    {
        if (Directory.Exists(_dir)) Directory.Delete(_dir, true);
    }

    // 連続失敗で諦めたチャンクが残っても、他に持ち越すチャンクが無ければ Pending は 0 になる
    [Fact]
    public void GaveUpChunk_IsNotCountedAsPending()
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

        var save = new WorldSaveService(_dir);
        var runner = new AutosaveRunner();

        AutosaveResult r = null!;
        for (int i = 1; i <= 5; i++)
            r = runner.Run(world, save, reg, int.MaxValue);

        Assert.Equal(new[] { bad.Pos }, r.GaveUp.ToArray());
        Assert.Equal(1, runner.GaveUpCount);

        // 諦めた後の定期保存（上限 16）では、諦めたチャンクは試さず、持ち越しも 0 のはず
        var after = runner.Run(world, save, reg, 16);
        Assert.Empty(after.Failed);
        Assert.Equal(0, after.Pending);
    }
}
