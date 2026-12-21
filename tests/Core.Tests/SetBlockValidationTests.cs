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

    // 方針: 範囲外の ID は例外ではなく air（ID 0）の定義を返す。描画側で範囲外の ID を引いても落ちないようにするため。
    [Fact]
    public void Get_OutOfRangeId_ReturnsAirDefinition()
    {
        var reg = new BlockRegistry();
        reg.Register(new BlockDefinition("base:stone", true, default));
        ushort outOfRange = (ushort)(reg.Count + 5);

        var def = reg.Get(outOfRange);

        Assert.Equal("base:air", def.Name);
    }
}
