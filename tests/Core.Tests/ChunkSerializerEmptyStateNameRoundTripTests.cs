using SandBox.Core;
using Xunit;

namespace Core.Tests;

// #445 の読み込み側（長さ 0 の状態名は破損）に対応する書込側の確認。
// 書込側が空の状態名を書けると、読み込み側が拒否するファイルが出来てしまうので、書込を拒否する。
public class ChunkSerializerEmptyStateNameRoundTripTests
{
    [Fact]
    public void ZeroLengthStateName_IsRefusedOnSerialize()
    {
        var reg = new BlockRegistry();
        var chunk = new Chunk(new ChunkPos(0, 0));
        chunk.BehaviorStates[0] = new BlockBehaviorState("", 0, false, 0);

        var ex = Assert.Throws<ChunkNotSavableException>(() => new ChunkSerializer().Serialize(chunk, reg));

        Assert.Contains("状態名が空", ex.Message);
    }
}
