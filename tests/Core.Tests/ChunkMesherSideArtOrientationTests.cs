using SandBox.Core;
using Xunit;

namespace Core.Tests;

public class ChunkMesherSideArtOrientationTests
{
    private static readonly Color32 Base = new(200, 100, 50);

    private static (BlockRegistry reg, World world, Chunk chunk) Setup()
    {
        var reg = new BlockRegistry();
        var world = new World(reg);
        var chunk = new Chunk(new ChunkPos(0, 0));
        world.AddChunk(chunk);
        return (reg, world, chunk);
    }

    private static MeshData Build(World w, BlockRegistry r) => new ChunkMesher().Build(w, new ChunkPos(0, 0), r);

    // 絵は画像の上が V 小。側面ではブロックの上端（Y が大きい頂点）の V が下端より小さくなければならない
    [Fact]
    public void SideArt_BlockTopEdge_HasSmallerV_ThanBottomEdge()
    {
        var (reg, world, chunk) = Setup();
        var grass = reg.Register(new BlockDefinition("t:grass", true, Base,
            Faces: new BlockFaceTextures("art:grass_top", "art:grass_side", "art:dirt")));
        chunk.Set(5, 5, 5, grass);
        var mesh = Build(world, reg);

        var idx = Enumerable.Range(0, mesh.Vertices.Count).Where(i => mesh.Normals[i].X > 0.5f).ToList();
        Assert.Equal(4, idx.Count);
        var topV = idx.Where(i => mesh.Vertices[i].Y > 5.5f).Select(i => mesh.Uvs[i].Y).ToList();
        var botV = idx.Where(i => mesh.Vertices[i].Y < 5.5f).Select(i => mesh.Uvs[i].Y).ToList();
        Assert.Equal(2, topV.Count);
        Assert.Equal(2, botV.Count);
        Assert.True(topV.Max() < botV.Min(), $"top V {topV.Max()} should be < bottom V {botV.Min()}");
    }

    // 上面は反転しない（非側面は従来どおり）
    [Fact]
    public void TopArt_IsNotFlipped()
    {
        var (reg, world, chunk) = Setup();
        var grass = reg.Register(new BlockDefinition("t:grass", true, Base,
            Faces: new BlockFaceTextures("art:grass_top", "art:grass_side", "art:dirt")));
        chunk.Set(5, 5, 5, grass);
        var mesh = Build(world, reg);
        var names = new[] { "grass_top", "grass_side", "dirt" };
        var top = Enumerable.Range(0, mesh.Vertices.Count).Where(i => mesh.Normals[i].Y > 0.5f).Select(i => mesh.Uvs[i]).ToArray();
        Assert.Equal(new[]
        {
            TextureAtlasLayout.CellUvFor("art:grass_top", names, 0, 0), TextureAtlasLayout.CellUvFor("art:grass_top", names, 0, 1),
            TextureAtlasLayout.CellUvFor("art:grass_top", names, 1, 1), TextureAtlasLayout.CellUvFor("art:grass_top", names, 1, 0),
        }, top);
    }
}
