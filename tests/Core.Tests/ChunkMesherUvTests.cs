using SandBox.Core;
using Xunit;

namespace Core.Tests;

public class ChunkMesherUvTests
{
    private static readonly Color32 Base = new(200, 100, 50);

    private static (BlockRegistry reg, World world, Chunk chunk, ushort stone) Setup()
    {
        var reg = new BlockRegistry();
        var stone = reg.Register(new BlockDefinition("t:stone", true, Base));
        var world = new World(reg);
        var chunk = new Chunk(new ChunkPos(0, 0));
        world.AddChunk(chunk);
        return (reg, world, chunk, stone);
    }

    private static MeshData Build(World w, BlockRegistry r) => new ChunkMesher().Build(w, new ChunkPos(0, 0), r);

    private static Vec2[] Quad(string pattern) => new[]
    {
        TextureAtlasLayout.CellUv(pattern, 0, 0), TextureAtlasLayout.CellUv(pattern, 0, 1),
        TextureAtlasLayout.CellUv(pattern, 1, 1), TextureAtlasLayout.CellUv(pattern, 1, 0),
    };

    [Fact]
    public void TwoAdjacentBlocks_UvCountMatchesVertexCount()
    {
        var (reg, world, chunk, stone) = Setup();
        chunk.Set(5, 5, 5, stone);
        chunk.Set(6, 5, 5, stone);
        var mesh = Build(world, reg);
        Assert.True(mesh.Vertices.Count > 0);
        Assert.Equal(mesh.Vertices.Count, mesh.Uvs.Count);
    }

    [Fact]
    public void SingleBlock_AllSixFacesUseSpeckleCornerOrder()
    {
        var (reg, world, chunk, stone) = Setup();
        chunk.Set(5, 5, 5, stone);
        var mesh = Build(world, reg);
        Assert.Equal(24, mesh.Vertices.Count);
        var expected = Quad("speckle");
        for (int f = 0; f < 6; f++)
            for (int i = 0; i < 4; i++)
                Assert.Equal(expected[i], mesh.Uvs[f * 4 + i]);
    }

    [Fact]
    public void FlatTexture_Vertex0UsesFlatCell()
    {
        var (reg, world, chunk, _) = Setup();
        var flat = reg.Register(new BlockDefinition("t:flat", true, Base, null, null, "flat"));
        chunk.Set(5, 5, 5, flat);
        var mesh = Build(world, reg);
        Assert.Equal(TextureAtlasLayout.CellUv("flat", 0, 0), mesh.Uvs[0]);
    }

    [Fact]
    public void GrainAndDefaultBlocks_EachUseOwnCell()
    {
        var (reg, world, chunk, stone) = Setup();
        var grain = reg.Register(new BlockDefinition("t:grain", true, Base, null, null, "grain"));
        chunk.Set(5, 5, 5, grain);
        chunk.Set(9, 5, 5, stone);
        var mesh = Build(world, reg);
        var g = Quad("grain");
        var s = Quad("speckle");
        for (int f = 0; f < mesh.Vertices.Count / 4; f++)
        {
            bool isGrain = mesh.Vertices[f * 4].X <= 6f;
            var expected = isGrain ? g : s;
            for (int i = 0; i < 4; i++) Assert.Equal(expected[i], mesh.Uvs[f * 4 + i]);
        }
    }

    [Fact]
    public void ShapedBlock_HasUvPerVertexAndStartsAtCellOrigin()
    {
        var (reg, world, chunk, _) = Setup();
        var shape = new BlockShape("fence", false,
            new Box(new Vec3(0.375f, 0, 0.375f), new Vec3(0.625f, 1, 0.625f)), Array.Empty<ShapeArm>());
        var fence = reg.Register(new BlockDefinition("t:fence", false, new Color32(10, 20, 30), null, shape, "grain"));
        chunk.Set(5, 5, 5, fence);
        var mesh = Build(world, reg);
        Assert.True(mesh.Vertices.Count > 0);
        Assert.Equal(mesh.Vertices.Count, mesh.Uvs.Count);
        Assert.Equal(TextureAtlasLayout.CellUv("grain", 0, 0), mesh.Uvs[0]);
    }

    [Fact]
    public void AoFlippedFace_KeepsUvOrder()
    {
        var (reg, world, chunk, stone) = Setup();
        for (int x = 3; x <= 7; x++)
            for (int z = 3; z <= 7; z++)
                chunk.Set(x, 5, z, stone);
        chunk.Set(4, 6, 4, stone);
        var mesh = Build(world, reg);
        var up = new Vec3(0, 1, 0);
        int s = -1;
        for (int i = 0; i < mesh.Vertices.Count; i++)
            if (mesh.Normals[i] == up && MeshNear.Near(mesh.Vertices[i], new Vec3(5, 6, 5)) && MeshNear.Near(mesh.Vertices[i + 2], new Vec3(6, 6, 6))) { s = i; break; }
        Assert.True(s >= 0);
        // 対角線が反転していること（AO の前提）
        Assert.Equal(new[] { s + 1, s + 2, s + 3, s + 1, s + 3, s }, mesh.Indices.Skip(s / 4 * 6).Take(6).ToArray());
        var expected = Quad("speckle");
        for (int i = 0; i < 4; i++) Assert.Equal(expected[i], mesh.Uvs[s + i]);
    }

    [Theory]
    [InlineData("speckle")]
    [InlineData("grain")]
    [InlineData("blocks")]
    [InlineData("leafy")]
    [InlineData("flat")]
    public void AllUvsStayInsideOwnCell(string pattern)
    {
        var (reg, world, chunk, _) = Setup();
        var b = reg.Register(new BlockDefinition("t:p", true, Base, null, null, pattern));
        chunk.Set(5, 5, 5, b);
        var mesh = Build(world, reg);
        int index = TextureAtlasLayout.CellIndex(pattern);
        float u0 = (index % TextureAtlasLayout.Columns) / (float)TextureAtlasLayout.Columns;
        float v0 = (index / TextureAtlasLayout.Columns) / (float)TextureAtlasLayout.Rows;
        float u1 = u0 + 1f / TextureAtlasLayout.Columns;
        float v1 = v0 + 1f / TextureAtlasLayout.Rows;
        Assert.NotEmpty(mesh.Uvs);
        foreach (var uv in mesh.Uvs)
        {
            Assert.InRange(uv.X, 0f, 1f);
            Assert.InRange(uv.Y, 0f, 1f);
            Assert.InRange(uv.X, u0, u1);
            Assert.InRange(uv.Y, v0, v1);
        }
    }
}
