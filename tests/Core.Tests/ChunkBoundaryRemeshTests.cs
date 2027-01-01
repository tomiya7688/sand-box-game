using SandBox.Core;
using Xunit;

namespace Core.Tests;

public class ChunkBoundaryRemeshTests
{
    private static readonly Color32 Base = new(200, 100, 50);
    private static readonly Color32 L2 = new(172, 86, 43);

    private static (BlockRegistry reg, World world, ushort stone) Setup()
    {
        var reg = new BlockRegistry();
        var stone = reg.Register(new BlockDefinition("t:stone", true, Base));
        return (reg, new World(reg), stone);
    }

    private static Chunk Add(World world, int cx, int cz)
    {
        var c = new Chunk(new ChunkPos(cx, cz));
        world.AddChunk(c);
        return c;
    }

    private static int TopFaceStart(MeshData mesh, int x, int y, int z)
    {
        var up = new Vec3(0, 1, 0);
        var v0 = new Vec3(x, y + 1, z);
        for (int i = 0; i < mesh.Vertices.Count; i++)
            if (mesh.Normals[i] == up && MeshNear.Near(mesh.Vertices[i], v0) && MeshNear.Near(mesh.Vertices[i + 2], new Vec3(x + 1, y + 1, z + 1))) return i;
        throw new InvalidOperationException("top face not found");
    }

    [Fact]
    public void AddChunk_MarksLoadedDiagonalNeighbourMeshDirty()
    {
        var (_, world, _) = Setup();
        var origin = Add(world, 0, 0);
        origin.MeshDirty = false;

        Add(world, 1, 1);

        Assert.True(origin.MeshDirty);
    }

    [Theory]
    [InlineData(0, 0, -1, -1)]
    [InlineData(15, 0, 1, -1)]
    [InlineData(0, 15, -1, 1)]
    [InlineData(15, 15, 1, 1)]
    public void SetBlock_AtCorner_MarksDiagonalNeighbourMeshDirty(int lx, int lz, int dx, int dz)
    {
        var (_, world, stone) = Setup();
        var center = Add(world, 0, 0);
        var diagonal = Add(world, dx, dz);
        center.MeshDirty = false;
        diagonal.MeshDirty = false;

        world.SetBlock(new WorldPos(lx, 5, lz), stone);

        Assert.True(diagonal.MeshDirty);
    }

    [Fact]
    public void SetBlock_AtEdgeMiddle_DoesNotMarkDiagonalNeighbours()
    {
        var (_, world, stone) = Setup();
        var center = Add(world, 0, 0);
        var diagonals = new[] { Add(world, -1, -1), Add(world, 1, -1), Add(world, -1, 1), Add(world, 1, 1) };
        center.MeshDirty = false;
        foreach (var d in diagonals) d.MeshDirty = false;

        world.SetBlock(new WorldPos(8, 5, 0), stone);

        foreach (var d in diagonals) Assert.False(d.MeshDirty);
    }

    [Fact]
    public void EdgeNeighbourBlock_DarkensTopFaceVerticesAfterRemesh()
    {
        var (reg, world, stone) = Setup();
        Add(world, 0, 0);
        Add(world, 1, 0);
        world.SetBlock(new WorldPos(15, 5, 5), stone);

        world.SetBlock(new WorldPos(16, 6, 5), stone);

        var mesh = new ChunkMesher().Build(world, new ChunkPos(0, 0), reg);
        int s = TopFaceStart(mesh, 15, 5, 5);
        Assert.Equal(Base, mesh.Colors[s]);
        Assert.Equal(Base, mesh.Colors[s + 1]);
        Assert.Equal(L2, mesh.Colors[s + 2]);
        Assert.Equal(L2, mesh.Colors[s + 3]);
    }

    [Fact]
    public void DiagonalNeighbourBlock_DarkensCornerVertexAfterRemesh()
    {
        var (reg, world, stone) = Setup();
        var center = Add(world, 0, 0);
        Add(world, 1, 1);
        world.SetBlock(new WorldPos(15, 5, 15), stone);
        center.MeshDirty = false;

        world.SetBlock(new WorldPos(16, 6, 16), stone);

        Assert.True(center.MeshDirty);
        var mesh = new ChunkMesher().Build(world, new ChunkPos(0, 0), reg);
        int s = TopFaceStart(mesh, 15, 5, 15);
        Assert.Equal(Base, mesh.Colors[s]);
        Assert.Equal(Base, mesh.Colors[s + 1]);
        Assert.Equal(L2, mesh.Colors[s + 2]);
        Assert.Equal(Base, mesh.Colors[s + 3]);
    }

    // #197: 動くブロックの描画ノードは、そのマスのチャンクの面が作り直し済みになってから生成・解放する
    [Fact]
    public void IsMeshSettledAt_FollowsChunkMeshDirtyFlag()
    {
        var reg = new BlockRegistry();
        var world = new World(reg);
        var chunk = new Chunk(new ChunkPos(0, 0));
        world.AddChunk(chunk);
        var inside = new WorldPos(5, 5, 5);

        chunk.MeshDirty = true;
        Assert.False(world.IsMeshSettledAt(inside));
        chunk.MeshDirty = false;
        Assert.True(world.IsMeshSettledAt(inside));
        // 読み込まれていないチャンクは作り直す対象が無いので、済みとして扱う
        Assert.True(world.IsMeshSettledAt(new WorldPos(500, 5, 500)));
    }
}
