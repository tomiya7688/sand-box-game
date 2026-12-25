using SandBox.Core;
using Xunit;

namespace Core.Tests;

// #445 の読込側（長さ 0 の状態名は破損）に対応する書込側の確認。
// 書込側が空の状態名を書けると、読込側が拒否するファイルが出来てしまう（往復で壊れる）。
public class ChunkSerializerEmptyStateNameRoundTripTests
{
    [Fact]
    public void ZeroLengthStateName_RoundTripDoesNotReportCorrupt()
    {
        var reg = new BlockRegistry();
        var chunk = new Chunk(new ChunkPos(0, 0));
        chunk.BehaviorStates[0] = new BlockBehaviorState("", 0, false, 0);

        var ser = new ChunkSerializer();
        var result = ser.Deserialize(ser.Serialize(chunk, reg), new ChunkPos(0, 0), reg);

        Assert.False(result.Corrupt);
    }
}
