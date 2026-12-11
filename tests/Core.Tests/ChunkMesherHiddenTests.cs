using SandBox.Core;
using Xunit;

namespace Core.Tests;

public class ChunkMesherHiddenTests
{
    private static readonly Color32 FenceColor = new(10, 20, 30);
    private static readonly Box C = new(new Vec3(0.375f, 0, 0.375f), new Vec3(0.625f, 1, 0.625f));
    private static readonly Box E = new(new Vec3(0.625f, 0, 0.4375f), new Vec3(1, 1, 0.5625f));
    private static readonly Box W = new(new Vec3(0, 0, 0.4375f), new Vec3(0.375f, 1, 0.5625f));

    private static BlockShape FenceShape() => new("fence", false, C, new[]
    {
        new ShapeArm(new ArmCondition("fence", Direction.East, null), E),
        new ShapeArm(new ArmCondition("fence", Direction.West, null), W),
    });

    private static (BlockRegistry reg, World world, Chunk chunk, ushort fence, ushort stone) Setup()
    {
        var reg = new BlockRegistry();
        var fence = reg.Register(new BlockDefinition("t:fence", false, FenceColor, null, FenceShape()));
        var stone = reg.Register(new BlockDefinition("t:stone", true, new Color32(1, 2, 3)));
        var world = new World(reg);
        var chunk = new Chunk(new ChunkPos(0, 0));
        world.AddChunk(chunk);
        return (reg, world, chunk, fence, stone);
    }

    private static IReadOnlySet<WorldPos> Hidden(params WorldPos[] cells) => new HashSet<WorldPos>(cells);

    private static MeshData Build(World w, BlockRegistry r, IReadOnlySet<WorldPos> hidden) =>
        new ChunkMesher().Build(w, new ChunkPos(0, 0), r, new HashSet<ushort>(), hidden);

    [Fact]
    public void HiddenBlock_EmitsNoFaces()
    {
        var (reg, world, chunk, _, stone) = Setup();
        chunk.Set(5, 5, 5, stone);

        var mesh = Build(world, reg, Hidden(new WorldPos(5, 5, 5)));
        Assert.Empty(mesh.Vertices);
    }

    [Fact]
    public void HiddenBlock_ExposesNeighborFace()
    {
        var (reg, world, chunk, _, stone) = Setup();
        chunk.Set(5, 5, 5, stone);
        chunk.Set(6, 5, 5, stone);

        // 隠さないときは両方の隣接面が消えて 10 面
        Assert.Equal(10 * 4, Build(world, reg, Hidden()).Vertices.Count);

        // 右の石を隠すと、左の石の +X 面（隠したマスに向く面）が出る → 6 面
        var mesh = Build(world, reg, Hidden(new WorldPos(6, 5, 5)));
        Assert.Equal(6 * 4, mesh.Vertices.Count);
        Assert.Contains(mesh.Normals, n => n == new Vec3(1, 0, 0));
    }

    [Fact]
    public void EmptyHiddenSet_SameAsFourArgBuild()
    {
        var (reg, world, chunk, fence, stone) = Setup();
        chunk.Set(5, 4, 5, stone);
        chunk.Set(5, 5, 5, fence);
        chunk.Set(6, 5, 5, fence);
        chunk.Set(6, 5, 6, stone);

        var four = new ChunkMesher().Build(world, new ChunkPos(0, 0), reg);
        var five = Build(world, reg, Hidden());
        Assert.Equal(four.Vertices, five.Vertices);
        Assert.Equal(four.Indices, five.Indices);
    }

    [Fact]
    public void HiddenShapedBlock_EmitsNothing()
    {
        var (reg, world, chunk, fence, _) = Setup();
        chunk.Set(5, 5, 5, fence);

        Assert.Equal(24, Build(world, reg, Hidden()).Vertices.Count);
        Assert.Empty(Build(world, reg, Hidden(new WorldPos(5, 5, 5))).Vertices);
    }

    [Fact]
    public void HiddenCellInNeighborChunk_ExposesBoundaryFace()
    {
        var reg = new BlockRegistry();
        var stone = reg.Register(new BlockDefinition("base:stone", true, default));
        var world = new World(reg);
        var a = new Chunk(new ChunkPos(0, 0));
        var b = new Chunk(new ChunkPos(-1, 0));
        a.Set(0, 5, 5, stone);
        b.Set(15, 5, 5, stone);
        world.AddChunk(a);
        world.AddChunk(b);

        // 隣のチャンクの石（world x = -1）を隠す → a の x=0 の面（-X 向き）が出る
        Assert.Equal(5 * 4, Build(world, reg, Hidden()).Vertices.Count);

        var mesh = Build(world, reg, Hidden(new WorldPos(-1, 5, 5)));
        Assert.Equal(6 * 4, mesh.Vertices.Count);
        Assert.Contains(mesh.Normals, n => n == new Vec3(-1, 0, 0));
    }
}
