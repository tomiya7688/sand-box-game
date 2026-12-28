using SandBox.Core;
using Xunit;

namespace Core.Tests;

// 保存の持ち越し数（Pending）の境界。AutosaveRunner.Run の保存停止の分岐と、再試行中のチャンクの扱いを確かめる。
public class AutosavePendingCountTests : IDisposable
{
    private readonly string _dir = Path.Combine(Path.GetTempPath(), "autosave_pending_count_" + Guid.NewGuid().ToString("N"));

    public void Dispose()
    {
        if (Directory.Exists(_dir)) Directory.Delete(_dir, true);
    }

    // 保存で必ず失敗する状態（状態名が上限を超える）にして、ダーティにする
    private static void Break(Chunk c)
    {
        c.SetBehaviorState(0, 0, 0, new BlockBehaviorState(new string('a', BehaviorDefinition.MaxStateNameBytes + 1), 0, false, 0));
        c.SaveDirty = true;
    }

    // 保存停止（SaveRefusedReason）の分岐でも、諦めたチャンクは Pending に数えない（#495 と同じ扱い）
    [Fact]
    public void SaveRefused_GaveUpChunk_IsNotCountedAsPending()
    {
        var reg = new BlockRegistry();
        reg.Register(new BlockDefinition("base:stone", true, new Color32(1, 1, 1)));
        var world = new World(reg);
        var bad = new Chunk(new ChunkPos(0, 0));
        world.AddChunk(bad);
        Break(bad);

        var save = new WorldSaveService(_dir);
        var runner = new AutosaveRunner();
        for (int i = 1; i <= 5; i++)
            runner.Run(world, save, reg, int.MaxValue);
        Assert.Equal(1, runner.GaveUpCount);

        // 保存が止まった後の定期保存。試していない諦めたチャンクは持ち越しに数えないので 0 のはず
        save.SaveRefusedReason = "world.json が無いため保存を止めている";
        var refused = runner.Run(world, save, reg, 16);

        Assert.Equal(0, refused.Pending);
    }

    // 再試行中（まだ諦めていない）のチャンクは、上限で今回試されなければ Pending に数える
    [Fact]
    public void RetryingChunk_NotYetGivenUp_IsCountedAsPendingWhenNotAttempted()
    {
        var reg = new BlockRegistry();
        reg.Register(new BlockDefinition("base:stone", true, new Color32(1, 1, 1)));
        var world = new World(reg);
        var bad = new Chunk(new ChunkPos(0, 0));
        var good = new Chunk(new ChunkPos(1, 0));
        world.AddChunk(bad);
        world.AddChunk(good);
        Break(bad);
        good.SaveDirty = true;

        var save = new WorldSaveService(_dir);
        var runner = new AutosaveRunner();

        // 1回目: bad を1回だけ試して失敗させる（連続失敗 1、上限 5 には届かない）
        var first = runner.Run(world, save, reg, maxChunks: 1);
        Assert.Equal(new[] { bad.Pos }, first.Failed.ToArray());
        Assert.Equal(0, runner.GaveUpCount);

        // 2回目: 上限 1 なので good を試し、bad は再試行中のまま今回は試さない → Pending は 1
        var second = runner.Run(world, save, reg, maxChunks: 1);
        Assert.Empty(second.Failed);
        Assert.Empty(second.GaveUp);
        Assert.Equal(0, runner.GaveUpCount);
        Assert.Equal(1, second.Pending);
        Assert.True(bad.SaveDirty);
    }
}
