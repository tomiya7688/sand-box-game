using SandBox.Core;
using Xunit;

namespace Core.Tests;

// 復帰地点が解決できないとき（Issue #492 の後始末）: Respawn() が世界の外・固体の中へ復帰させないこと。ブロック ID はこのテスト専用の架空のもの。
public class RespawnFallbackTests
{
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

    // 復帰地点の Y が 256（世界の外）。立てる場所は無く、Resolve は丸めた Y=255 の空いているマスを返す
    [Fact]
    public void Respawn_SpawnAboveWorldTop_StaysInsideWorld()
    {
        var world = MakeWorld(out _);
        var state = new PlayerState(new WorldPos(4, 256, 4)) { RespawnResolver = p => RespawnSpot.Resolve(world, p) };

        state.Respawn();

        Assert.True(state.Position.Y <= Chunk.Height - 1, $"復帰位置が世界の外: {state.Position}");
    }

    // 復帰地点 Y=255 が固体で、その上に置ける場所が無い。Resolve は固体でない 1 マス下（Y=254）を返す
    [Fact]
    public void Respawn_SolidSpawnAtTopOfWorld_DoesNotLandInsideSolid()
    {
        var world = MakeWorld(out var stone);
        var top = new WorldPos(4, Chunk.Height - 1, 4);
        world.SetBlock(top, stone);
        var state = new PlayerState(top) { RespawnResolver = p => RespawnSpot.Resolve(world, p) };

        state.Respawn();

        Assert.Equal((ushort)0, world.GetBlock(state.Position));
    }

    // 復帰地点の下に隙間（空気）があり、床は Y=10 の固体。空中（Y=20）ではなく、床の上（Y=11）へ戻すこと
    [Fact]
    public void Resolve_FloatingSpawnOverGap_LandsOnSolidFloor()
    {
        var world = MakeWorld(out var stone);
        world.SetBlock(new WorldPos(4, 10, 4), stone);

        var spot = RespawnSpot.Resolve(world, new WorldPos(4, 20, 4));

        Assert.Equal(new WorldPos(4, 11, 4), spot);
    }

    // 列が全部固体で、立てる場所が無い。Y=255（世界の上端）に置き、警告を同じ警告の経路（List<string>）へ足すこと
    [Fact]
    public void Resolve_FullySolidColumn_PutsAtWorldTopAndWarns()
    {
        var world = MakeWorld(out var stone);
        for (int y = 0; y < Chunk.Height; y++) world.SetBlock(new WorldPos(4, y, 4), stone);
        var warnings = new List<string>();

        var spot = RespawnSpot.Resolve(world, new WorldPos(4, 100, 4), warnings);

        Assert.Equal(new WorldPos(4, Chunk.Height - 1, 4), spot);
        Assert.Equal(new[] { RespawnSpot.NoStandableSpotWarningInColumn }, warnings);
    }

    // 列が全部固体で立てる場所が無いが、出発地点（firstSpawn）が渡されている。復帰は出発地点へ移ること
    [Fact]
    public void Resolve_NoStandableSpotWithFirstSpawn_LandsOnFirstSpawn()
    {
        var world = MakeWorld(out var stone);
        for (int y = 0; y < Chunk.Height; y++) world.SetBlock(new WorldPos(4, y, 4), stone);
        var firstSpawn = new WorldPos(8, 20, 8);
        var warnings = new List<string>();

        var spot = RespawnSpot.Resolve(world, new WorldPos(4, 100, 4), warnings, firstSpawn);

        Assert.Equal(firstSpawn, spot);
        Assert.Equal(new[] { RespawnSpot.NoStandableSpotWarningWithSpawn }, warnings);
    }
}
