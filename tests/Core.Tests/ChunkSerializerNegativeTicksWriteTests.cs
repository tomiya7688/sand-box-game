using SandBox.Core;
using Xunit;

namespace Core.Tests;

// 動きの状態の TicksInState が負の値なら、書き出しの時点で拒否する（読込で破損になるファイルを作らない。#491）。
public class ChunkSerializerNegativeTicksWriteTests
{
    [Fact]
    public void Serialize_NegativeTicksInState_ThrowsArgumentOutOfRange()
    {
        var reg = new BlockRegistry();
        var stone = reg.Register(new BlockDefinition("t:stone", true, default));
        var chunk = new Chunk(new ChunkPos(0, 0));
        chunk.Set(0, 0, 0, stone);
        chunk.BehaviorStates[0] = new BlockBehaviorState("idle", -1, false, 0);

        Assert.Throws<ArgumentOutOfRangeException>(() => new ChunkSerializer().Serialize(chunk, reg));
    }
}
