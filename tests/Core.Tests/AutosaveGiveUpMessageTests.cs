using SandBox.Core;
using Xunit;

namespace Core.Tests;

// 同じ回の保存で「諦めたチャンク」と「今回だけ失敗したチャンク」が両方あるとき、画面の文（Message）に両方が出ること。
public class AutosaveGiveUpMessageTests : IDisposable
{
    private readonly string _dir = Path.Combine(Path.GetTempPath(), "autosave_giveup_msg_" + Guid.NewGuid().ToString("N"));

    public void Dispose()
    {
        if (Directory.Exists(_dir)) Directory.Delete(_dir, true);
    }

    // 保存で必ず失敗する状態（状態名が上限を超える）にして、ダーティにする
    private static void MakeBad(Chunk c)
    {
        c.SetBehaviorState(0, 0, 0, new BlockBehaviorState(new string('a', BehaviorDefinition.MaxStateNameBytes + 1), 0, false, 0));
        c.SaveDirty = true;
    }

    [Fact]
    public void GiveUpAndFreshFailureInSameRun_MessageNamesBothChunks()
    {
        var reg = new BlockRegistry();
        reg.Register(new BlockDefinition("base:stone", true, new Color32(1, 1, 1)));
        var world = new World(reg);
        var a = new Chunk(new ChunkPos(0, 0));
        var b = new Chunk(new ChunkPos(1, 0));
        world.AddChunk(a);
        world.AddChunk(b);
        var save = new WorldSaveService(_dir);
        var runner = new AutosaveRunner(2);

        // 1回目: a だけが失敗する（b はまだダーティでない）
        MakeBad(a);
        var first = runner.Run(world, save, reg, int.MaxValue);
        Assert.Equal(new[] { a.Pos }, first.Failed.ToArray());

        // 2回目: a は2回目の失敗で諦める。b は今回初めて失敗する
        MakeBad(b);
        var second = runner.Run(world, save, reg, int.MaxValue);
        Assert.Equal(new[] { a.Pos }, second.GaveUp.ToArray());
        Assert.Equal(new[] { a.Pos, b.Pos }.OrderBy(p => p.CZ).ThenBy(p => p.CX).ToArray(),
            second.Failed.OrderBy(p => p.CZ).ThenBy(p => p.CX).ToArray());

        // 今回失敗した b も、画面の文に出ていなければならない（諦めの文だけで b の失敗を隠さない）
        Assert.NotNull(second.Message);
        Assert.Contains(a.Pos.ToString(), second.Message);
        Assert.Contains(b.Pos.ToString(), second.Message);
    }
}
