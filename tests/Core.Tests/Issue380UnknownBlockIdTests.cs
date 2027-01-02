using SandBox.Core;
using Xunit;

namespace Core.Tests;

// Issue #380: 未登録のブロック ID は、消えたり描画が例外で止まったりせず、目立つ代替の見た目で描く。
public class Issue380UnknownBlockIdTests
{
    private static (BlockRegistry, World, ushort) Setup()
    {
        var reg = new BlockRegistry();
        var stone = reg.Register(new BlockDefinition("base:stone", true, default));
        var world = new World(reg);
        var chunk = new Chunk(new ChunkPos(0, 0));
        chunk.Set(5, 5, 5, 999);
        chunk.Set(6, 5, 5, stone);
        world.AddChunk(chunk);
        return (reg, world, stone);
    }

    [Fact]
    public void Mesher_UnregisteredBlockId_DrawsMagentaCubeAndWarnsOnce()
    {
        var (reg, world, _) = Setup();
        world.GetChunk(new ChunkPos(0, 0))!.Set(8, 5, 5, 999);

        var mesh = new ChunkMesher().Build(world, new ChunkPos(0, 0), reg, new HashSet<ushort>());

        // 代替の立方体 2 個（片方は石と接する 1 面が隠れる）と、石の 5 面
        Assert.Equal((5 + 6 + 5) * 4, mesh.Vertices.Count);
        Assert.Contains(mesh.Colors, c => c.R > 128 && c.B > 128 && c.G == 0);
        Assert.Contains("999", Assert.Single(mesh.Warnings));
    }

    // 代替で描いたブロックは、壊せる・上書きできる（例外にしない）
    [Fact]
    public void World_UnregisteredBlock_CanBeOverwritten()
    {
        var (_, world, _) = Setup();
        var pos = new WorldPos(5, 5, 5);

        Assert.False(world.IsUnbreakable(pos));
        world.SetBlock(pos, 0);

        Assert.Equal(0, world.GetBlock(pos));
    }

    // 視線の判定（PlayerController.RaycastLook と同じ形）は、未登録の ID で例外にならず、描いた代替の立方体に当たる（#380）
    [Fact]
    public void LookRaycast_UnregisteredId_HitsCubeWithoutThrowing()
    {
        var (reg, world, _) = Setup();
        bool Solid(ushort id) => !reg.TryGet(id, out var def) || def.IsOpaque || def.Shape is not null;

        var hit = VoxelRaycast.Cast(world, new Vec3(5.5f, 5.5f, 0.5f), new Vec3(0f, 0f, 1f), 10f, Solid);

        Assert.NotNull(hit);
        Assert.Equal(new WorldPos(5, 5, 5), hit!.Value.Block);
    }

    [Fact]
    public void TryGet_UnregisteredId_ReturnsFalse_AndRegisteredIdReturnsTrue()
    {
        var (reg, _, stone) = Setup();
        Assert.False(reg.TryGet(999, out _));
        Assert.True(reg.TryGet(stone, out var def));
        Assert.Equal("base:stone", def.Name);
    }
}
