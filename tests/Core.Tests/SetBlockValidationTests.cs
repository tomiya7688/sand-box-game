using SandBox.Core;
using Xunit;

namespace Core.Tests;

// Issue #32: 未登録の ID で SetBlock すると、チャンクだけ書き換わって例外になっていた。
public class SetBlockValidationTests
{
    [Fact]
    public void SetBlock_UnregisteredId_ThrowsAndLeavesBlockUnchanged()
    {
        var reg = new BlockRegistry();
        var stone = reg.Register(new BlockDefinition("base:stone", true, default));
        var world = new World(reg);
        world.AddChunk(new Chunk(new ChunkPos(0, 0)));
        var pos = new WorldPos(3, 10, 4);
        world.SetBlock(pos, stone);

        ushort unregistered = (ushort)(reg.Count + 5);
        Assert.Throws<ArgumentOutOfRangeException>(() => world.SetBlock(pos, unregistered));

        // 例外のあとも、元の石のまま（チャンクに未登録 ID が書かれていないこと）。
        Assert.Equal(stone, world.GetBlock(pos));
    }

    // #151 の判断: 範囲外の ID は air に化けさせず例外にする（ItemRegistry と同じ）。
    // 保存の読み込み（ChunkSerializer）と World.SetBlock は既に範囲を検査しているので、通常の経路では起きない。
    [Fact]
    public void Get_OutOfRangeId_Throws()
    {
        var reg = new BlockRegistry();
        reg.Register(new BlockDefinition("base:stone", true, default));
        ushort outOfRange = (ushort)(reg.Count + 5);

        Assert.Throws<ArgumentOutOfRangeException>(() => reg.Get(outOfRange));
    }
}
