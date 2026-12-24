using SandBox.Core;
using Xunit;

namespace Core.Tests;

public class BehaviorStateNameSurrogateTests
{
    // 決定: 孤立サロゲートを含む状態名は、読込（行動定義 JSON）の時点で理由を付けて拒否する。黙って別の名前に変えない。
    [Fact]
    public void LoneSurrogateStateName_IsRejectedOnLoadWithReason()
    {
        var json = "{\"id\":\"m:x\",\"initial\":\"s\",\"states\":{\"a\\uD800b\":{}}}";

        var def = BehaviorJson.Parse(json, out var error);

        Assert.Null(def);
        Assert.Contains("孤立サロゲート", error);
    }

    // 孤立していない組（サロゲートペア）は、保存・読込で同じ名前に戻る（符号化を変えたことで壊れていないこと）。
    [Fact]
    public void SurrogatePairStateName_RoundTripsExactly()
    {
        var reg = new BlockRegistry();
        var chunk = new Chunk(new ChunkPos(0, 0));
        chunk.BehaviorStates[0] = new BlockBehaviorState("a\uD83D\uDE00b", 1, false, 0);

        var ser = new ChunkSerializer();
        var result = ser.Deserialize(ser.Serialize(chunk, reg), new ChunkPos(0, 0), reg);

        Assert.False(result.Corrupt);
        Assert.Equal("a\uD83D\uDE00b", result.Chunk!.BehaviorStates[0].CurrentState);
    }
}
