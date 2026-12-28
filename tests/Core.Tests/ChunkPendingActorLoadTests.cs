using SandBox.Core;
using Xunit;

namespace Core.Tests;

// Issue #520: 操作者のいない保留は、保存して読み込んだ後に残らない（次の Tick で遷移を黙って飛ばさないため）。
// 操作者は保存されないので、読み込んだ保留は必ず操作者なしになる。
public class ChunkPendingActorLoadTests
{
    [Fact]
    public void PendingWithoutActor_IsNotPendingAfterSaveAndLoad()
    {
        var reg = new BlockRegistry();
        var ser = new ChunkSerializer();
        var chunk = new Chunk(new ChunkPos(1, 1));
        chunk.SetBehaviorState(2, 10, 2, new BlockBehaviorState("opening", 7, true, 9));

        var result = ser.Deserialize(ser.Serialize(chunk, reg), new ChunkPos(1, 1), reg);

        Assert.False(result.Corrupt);
        var s = result.Chunk!.GetBehaviorState(2, 10, 2)!.Value;
        Assert.False(s.InteractPending);
    }

    [Fact]
    public void PendingWithoutActor_SkipsNoTransitionAfterReload()
    {
        // 読込後に保留が残っていると、操作者のない has・take・give・damage の遷移が黙って飛ばされ、待ちが消える。
        // 読込後の状態は、保留なしの状態と同じ扱いになる（ticks も状態名も変わらない）。
        var reg = new BlockRegistry();
        var ser = new ChunkSerializer();
        var chunk = new Chunk(new ChunkPos(1, 1));
        chunk.SetBehaviorState(2, 10, 2, new BlockBehaviorState("opening", 7, true, 9));

        var result = ser.Deserialize(ser.Serialize(chunk, reg), new ChunkPos(1, 1), reg);

        var s = result.Chunk!.GetBehaviorState(2, 10, 2)!.Value;
        Assert.Equal(new BlockBehaviorState("opening", 7, false, 9), s);
    }
}
