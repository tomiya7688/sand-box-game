using SandBox.Core;
using Xunit;

namespace Core.Tests;

// Issue #492: 復帰地点が固体の中のとき、復帰は立てる場所（空気で、下が固体）へ移る。ブロック ID はこのテスト専用の架空のもの。
public class RespawnSolidSpotTests
{
    private static readonly WorldPos P = new(4, 10, 4);

    // テスト専用の ID を、名前空間と名前の 2 つの文字列から実行時に作る（C# に名前空間付きの文字列リテラルを書かない）
    private static string TestBlockId(string ns, string name) => ns + ":" + name;

    private static World MakeWorld(out ushort stone)
    {
        var registry = new BlockRegistry();
        var world = new World(registry);
        world.AddChunk(new Chunk(new ChunkPos(0, 0)));
        stone = registry.Register(new BlockDefinition(TestBlockId("zz", "stone"), true, new Color32(9, 9, 9)));
        return world;
    }

    // 復帰地点 P が固体の中。その 1 マス上は空気で、下（P）が固体なので立てる。復帰はそのマスへ移る
    [Fact]
    public void Respawn_InsideSolid_MovesToStandableAirAbove()
    {
        var world = MakeWorld(out var stone);
        world.SetBlock(P, stone);
        var state = new PlayerState(P) { RespawnResolver = p => RespawnSpot.Resolve(world, p) };

        state.Respawn();

        Assert.Equal(new WorldPos(P.X, P.Y + 1, P.Z), state.Position);
    }

    // 復帰地点が既に立てる場所なら、そのまま使う
    [Fact]
    public void Respawn_StandableSpawn_IsUnchanged()
    {
        var world = MakeWorld(out var stone);
        world.SetBlock(new WorldPos(P.X, P.Y - 1, P.Z), stone);
        var state = new PlayerState(P) { RespawnResolver = p => RespawnSpot.Resolve(world, p) };

        state.Respawn();

        Assert.Equal(P, state.Position);
    }
}
