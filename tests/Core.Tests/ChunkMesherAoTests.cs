using SandBox.Core;
using Xunit;

namespace Core.Tests;

public class ChunkMesherAoTests
{
    private static readonly Color32 Base = new(200, 100, 50);
    private static readonly Color32 L2 = new(172, 86, 43);
    private static readonly Color32 L1 = new(144, 72, 36);
    private static readonly Color32 L0 = new(110, 55, 28);
    private static readonly Color32 FenceColor = new(10, 20, 30);

    private static (BlockRegistry reg, World world, Chunk chunk, ushort stone) Setup()
    {
        var reg = new BlockRegistry();
        var stone = reg.Register(new BlockDefinition("t:stone", true, Base));
        var world = new World(reg);
        var chunk = new Chunk(new ChunkPos(0, 0));
        world.AddChunk(chunk);
        return (reg, world, chunk, stone);
    }

    private static MeshData Build(World w, BlockRegistry r, IReadOnlySet<ushort>? animated = null) =>
        animated is null
            ? new ChunkMesher().Build(w, new ChunkPos(0, 0), r)
            : new ChunkMesher().Build(w, new ChunkPos(0, 0), r, animated);

    /// <summary>ブロック (x,y,z) の上面の先頭頂点の位置（頂点 0 は (x, y+1, z)）。</summary>
    private static int TopFaceStart(MeshData mesh, int x, int y, int z)
    {
        var up = new Vec3(0, 1, 0);
        var v0 = new Vec3(x, y + 1, z);
        for (int i = 0; i < mesh.Vertices.Count; i++)
            if (mesh.Normals[i] == up && MeshNear.Near(mesh.Vertices[i], v0) && MeshNear.Near(mesh.Vertices[i + 2], new Vec3(x + 1, y + 1, z + 1))) return i;
        throw new InvalidOperationException("top face not found");
    }

    private static void Floor(Chunk chunk, ushort id)
    {
        for (int x = 3; x <= 7; x++)
            for (int z = 3; z <= 7; z++)
                chunk.Set(x, 5, z, id);
    }

    private static int[] DefaultIndices(int s) => new[] { s, s + 1, s + 2, s, s + 2, s + 3 };

    private static int[] IndicesAt(MeshData mesh, int s)
    {
        // 面ごとに 6 個ずつ、頂点 4 個ずつ。頂点 s の面は index 領域で s/4*6 から始まる。
        return mesh.Indices.Skip(s / 4 * 6).Take(6).ToArray();
    }

    [Fact]
    public void FlatFloor_TopFaceOfCenterBlock_HasBaseColorAndDefaultSplit()
    {
        var (reg, world, chunk, stone) = Setup();
        Floor(chunk, stone);
        var mesh = Build(world, reg);
        int s = TopFaceStart(mesh, 5, 5, 5);
        for (int i = 0; i < 4; i++) Assert.Equal(Base, mesh.Colors[s + i]);
        Assert.Equal(DefaultIndices(s), IndicesAt(mesh, s));
    }

    [Fact]
    public void SideOccluder_DarkensOnlyMinusXVertices()
    {
        var (reg, world, chunk, stone) = Setup();
        Floor(chunk, stone);
        chunk.Set(4, 6, 5, stone);
        var mesh = Build(world, reg);
        int s = TopFaceStart(mesh, 5, 5, 5);
        Assert.Equal(L2, mesh.Colors[s]);
        Assert.Equal(L2, mesh.Colors[s + 1]);
        Assert.Equal(Base, mesh.Colors[s + 2]);
        Assert.Equal(Base, mesh.Colors[s + 3]);
    }

    [Fact]
    public void CornerOnly_DarkensVertex0AndFlipsDiagonal()
    {
        var (reg, world, chunk, stone) = Setup();
        Floor(chunk, stone);
        chunk.Set(4, 6, 4, stone);
        var mesh = Build(world, reg);
        int s = TopFaceStart(mesh, 5, 5, 5);
        Assert.Equal(L2, mesh.Colors[s]);
        Assert.Equal(Base, mesh.Colors[s + 1]);
        Assert.Equal(Base, mesh.Colors[s + 2]);
        Assert.Equal(Base, mesh.Colors[s + 3]);
        Assert.Equal(new[] { s + 1, s + 2, s + 3, s + 1, s + 3, s }, IndicesAt(mesh, s));
    }

    [Fact]
    public void BothSidesOccluded_Vertex0IsLevel0()
    {
        var (reg, world, chunk, stone) = Setup();
        Floor(chunk, stone);
        chunk.Set(4, 6, 5, stone);
        chunk.Set(5, 6, 4, stone);
        var mesh = Build(world, reg);
        int s = TopFaceStart(mesh, 5, 5, 5);
        Assert.Equal(L0, mesh.Colors[s]);
    }

    [Fact]
    public void VerticalFace_WallFootVerticesAreDarker()
    {
        var (reg, world, chunk, stone) = Setup();
        Floor(chunk, stone);
        chunk.Set(5, 6, 5, stone);
        var mesh = Build(world, reg);
        // 壁 (5,6,5) の +Z 面: 頂点 0 は (6,6,6)、頂点 3 は (5,6,6)
        var normal = new Vec3(0, 0, 1);
        int s = -1;
        for (int i = 0; i < mesh.Vertices.Count; i++)
            if (mesh.Normals[i] == normal && mesh.Vertices[i] == new Vec3(6, 6, 6)) { s = i; break; }
        Assert.True(s >= 0);
        Assert.Equal(new Vec3(5, 6, 6), mesh.Vertices[s + 3]);
        Assert.Equal(L1, mesh.Colors[s]);
        Assert.Equal(Base, mesh.Colors[s + 1]);
        Assert.Equal(Base, mesh.Colors[s + 2]);
        Assert.Equal(L1, mesh.Colors[s + 3]);
    }

    [Fact]
    public void ShapedBlock_KeepsFlatColorEvenNextToStone()
    {
        var reg = new BlockRegistry();
        var stone = reg.Register(new BlockDefinition("t:stone", true, Base));
        var fenceShape = new BlockShape("fence", false,
            new Box(new Vec3(0.375f, 0, 0.375f), new Vec3(0.625f, 1, 0.625f)), Array.Empty<ShapeArm>());
        var fence = reg.Register(new BlockDefinition("t:fence", false, FenceColor, null, fenceShape));
        var world = new World(reg);
        var chunk = new Chunk(new ChunkPos(0, 0));
        world.AddChunk(chunk);
        chunk.Set(5, 5, 5, fence);
        chunk.Set(4, 5, 5, stone);
        chunk.Set(5, 4, 5, stone);
        chunk.Set(5, 6, 5, stone);
        var mesh = Build(world, reg);
        // フェンスの頂点（法線が +Z の面など）はすべて FenceColor。石の面は基本色系。
        int fenceVerts = 0;
        for (int i = 0; i < mesh.Vertices.Count; i++)
        {
            var v = mesh.Vertices[i];
            bool inFence = v.X >= 5.375f && v.X <= 5.625f && v.Z >= 5.375f && v.Z <= 5.625f && v.Y >= 5f && v.Y <= 6f;
            if (inFence) { fenceVerts++; Assert.Equal(FenceColor, mesh.Colors[i]); }
        }
        Assert.True(fenceVerts > 0);
    }

    [Fact]
    public void ShapedBlock_DoesNotDarkenNeighborStoneFace()
    {
        var reg = new BlockRegistry();
        var stone = reg.Register(new BlockDefinition("t:stone", true, Base));
        var fenceShape = new BlockShape("fence", false,
            new Box(new Vec3(0.375f, 0, 0.375f), new Vec3(0.625f, 1, 0.625f)), Array.Empty<ShapeArm>());
        var fence = reg.Register(new BlockDefinition("t:fence", false, FenceColor, null, fenceShape));
        var world = new World(reg);
        var chunk = new Chunk(new ChunkPos(0, 0));
        world.AddChunk(chunk);
        chunk.Set(5, 5, 5, stone);
        chunk.Set(4, 6, 5, fence);
        chunk.Set(5, 6, 4, fence);
        chunk.Set(4, 6, 4, fence);
        var mesh = Build(world, reg);
        int s = TopFaceStart(mesh, 5, 5, 5);
        for (int i = 0; i < 4; i++) Assert.Equal(Base, mesh.Colors[s + i]);
        Assert.Equal(DefaultIndices(s), IndicesAt(mesh, s));
    }

    [Fact]
    public void AnimatedBlock_DoesNotDarkenNeighborFace()
    {
        var (reg, world, chunk, stone) = Setup();
        var door = reg.Register(new BlockDefinition("t:door", true, Base));
        chunk.Set(5, 5, 5, stone);
        chunk.Set(4, 6, 5, door);
        chunk.Set(5, 6, 4, door);
        chunk.Set(4, 6, 4, door);
        var mesh = Build(world, reg, new HashSet<ushort> { door });
        int s = TopFaceStart(mesh, 5, 5, 5);
        for (int i = 0; i < 4; i++) Assert.Equal(Base, mesh.Colors[s + i]);
        Assert.Equal(DefaultIndices(s), IndicesAt(mesh, s));
    }

    [Fact]
    public void ChunkEdge_UsesNeighborChunkOnlyWhenLoaded()
    {
        var (reg, world, chunk, stone) = Setup();
        chunk.Set(15, 5, 5, stone);

        var before = Build(world, reg);
        int s0 = TopFaceStart(before, 15, 5, 5);
        for (int i = 0; i < 4; i++) Assert.Equal(Base, before.Colors[s0 + i]);

        var neighbor = new Chunk(new ChunkPos(1, 0));
        neighbor.Set(0, 6, 5, stone); // ワールド座標 (16,6,5)
        world.AddChunk(neighbor);

        var after = Build(world, reg);
        int s = TopFaceStart(after, 15, 5, 5);
        Assert.Equal(Base, after.Colors[s]);
        Assert.Equal(Base, after.Colors[s + 1]);
        Assert.Equal(L2, after.Colors[s + 2]);
        Assert.Equal(L2, after.Colors[s + 3]);
    }
}
