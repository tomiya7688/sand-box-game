using SandBox.Core;
using Xunit;

namespace Core.Tests;

// Issue #380: 未登録のブロック ID は空気として黙って描かない。BlockRegistry.Get（#151）と同じく例外にする。
// 2026 年時点の実装では ChunkMesher が ArgumentOutOfRangeException を投げる（面が消える経路は無い）。
public class Issue380UnknownBlockIdTests
{
    [Fact]
    public void Mesher_UnregisteredBlockId_ThrowsInsteadOfRenderingAsAir()
    {
        var reg = new BlockRegistry();
        var stone = reg.Register(new BlockDefinition("base:stone", true, default));
        var world = new World(reg);
        var chunk = new Chunk(new ChunkPos(0, 0));
        chunk.Set(5, 5, 5, 999);
        chunk.Set(6, 5, 5, stone);
        world.AddChunk(chunk);

        Assert.Throws<ArgumentOutOfRangeException>(() =>
            new ChunkMesher().Build(world, new ChunkPos(0, 0), reg, new HashSet<ushort>()));
    }
}
