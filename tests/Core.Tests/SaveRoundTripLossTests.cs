using SandBox.Core;
using Xunit;

namespace SandBox.Core.Tests;

// Issue #142: 保存して読み直すと、状態がメッセージ無しに消えないことを確かめる。
public class SaveRoundTripLossTests
{
    [Fact]
    public void FacingOnBlockWithoutFacing_IsNotDroppedWithoutMessage()
    {
        var reg = new BlockRegistry();
        var stone = reg.Register(new BlockDefinition("test:stone", true, new Color32(1, 1, 1)));
        var chunk = new Chunk(new ChunkPos(0, 0));
        chunk.Set(1, 2, 3, stone);
        chunk.SetFacing(1, 2, 3, Facing.East);
        var serializer = new ChunkSerializer();

        var result = serializer.Deserialize(serializer.Serialize(chunk, reg), chunk.Pos, reg);

        Assert.False(result.Corrupt);
        // 保存できないなら、警告が要る
        Assert.True(result.Chunk!.GetFacing(1, 2, 3) == Facing.East || result.Warnings.Count > 0);
    }
}
