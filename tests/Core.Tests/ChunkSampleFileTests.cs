using SandBox.Core;
using Xunit;

namespace Core.Tests;

// #269: 旧形式（v1・v2）の実ファイルの見本を読む。見本は TestData/chunks に置き、
// tests 内で組んだバイト列ではなく、ディスク上のファイルを読む。
// 見本は ChunkSerializer と独立に、ファイル形式（SBCH・7bit 文字列・gzip）の仕様どおりに書いた（テストは書き直さない）。
public class ChunkSampleFileTests
{
    private static byte[] ReadSample(string name) =>
        File.ReadAllBytes(Path.Combine(AppContext.BaseDirectory, "TestData", "chunks", name));

    private static BlockRegistry RegistryWithStone(out ushort stone)
    {
        var reg = new BlockRegistry();
        stone = reg.Register(new BlockDefinition("base:stone", true, default));
        return reg;
    }

    [Fact]
    public void Version1SampleFile_LoadsBlocks()
    {
        var reg = RegistryWithStone(out var stone);

        var result = new ChunkSerializer().Deserialize(ReadSample("v1_sample.sbch"), new ChunkPos(4, -2), reg);

        Assert.False(result.Corrupt);
        Assert.Empty(result.Warnings);
        Assert.Equal(stone, result.Chunk!.Get(3, 20, 7));
        Assert.Equal(stone, result.Chunk.Get(0, 0, 0));
        Assert.Equal((ushort)0, result.Chunk.Get(1, 1, 1));
        // v1 には動きの状態の節が無い
        Assert.Empty(result.Chunk.BehaviorStates);
    }

    [Fact]
    public void Version2SampleFile_LoadsBehaviorStates()
    {
        var reg = RegistryWithStone(out var stone);

        var result = new ChunkSerializer().Deserialize(ReadSample("v2_sample.sbch"), new ChunkPos(4, -2), reg);

        Assert.False(result.Corrupt);
        Assert.Empty(result.Warnings);
        Assert.Equal(stone, result.Chunk!.Get(3, 20, 7));
        Assert.Single(result.Chunk.BehaviorStates);
        var s = result.Chunk.GetBehaviorState(3, 20, 7)!.Value;
        Assert.Equal("opening", s.CurrentState);
        Assert.Equal(7, s.TicksInState);
        Assert.Equal(9, s.ReceivedSignal);
        Assert.False(s.InteractPending);
    }

    [Fact]
    public void Version2SampleFile_ResavesAsCurrentVersion()
    {
        var reg = RegistryWithStone(out var stone);
        var ser = new ChunkSerializer();
        var loaded = ser.Deserialize(ReadSample("v2_sample.sbch"), new ChunkPos(4, -2), reg).Chunk!;

        var again = ser.Deserialize(ser.Serialize(loaded, reg), new ChunkPos(4, -2), reg);

        Assert.False(again.Corrupt);
        Assert.Equal(stone, again.Chunk!.Get(3, 20, 7));
        Assert.Equal("opening", again.Chunk.GetBehaviorState(3, 20, 7)!.Value.CurrentState);
    }
}
