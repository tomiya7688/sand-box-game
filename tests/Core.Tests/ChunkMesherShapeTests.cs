using SandBox.Core;
using Xunit;

namespace Core.Tests;

public class ChunkMesherShapeTests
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

    private static (BlockRegistry reg, World world, Chunk chunk, ushort fence, ushort stone) Setup(bool fenceOpaque = false)
    {
        var reg = new BlockRegistry();
        var fence = reg.Register(new BlockDefinition("t:fence", fenceOpaque, FenceColor, null, FenceShape()));
        var stone = reg.Register(new BlockDefinition("t:stone", true, new Color32(1, 2, 3)));
        var world = new World(reg);
        var chunk = new Chunk(new ChunkPos(0, 0));
        world.AddChunk(chunk);
        return (reg, world, chunk, fence, stone);
    }

    private static MeshData Build(World w, BlockRegistry r) => new ChunkMesher().Build(w, new ChunkPos(0, 0), r);

    [Fact]
    public void SingleFence_EmitsCenterOnly()
    {
        var (reg, world, chunk, fence, _) = Setup();
        chunk.Set(5, 5, 5, fence);
        var mesh = Build(world, reg);
        Assert.Equal(24, mesh.Vertices.Count);
        Assert.Equal(36, mesh.Indices.Count);
        Assert.All(mesh.Colors, c => Assert.Equal(FenceColor, c));
    }

    [Fact]
    public void TwoFences_EmitCenterAndArms()
    {
        var (reg, world, chunk, fence, _) = Setup();
        chunk.Set(5, 5, 5, fence);
        chunk.Set(6, 5, 5, fence);
        Assert.Equal(96, Build(world, reg).Vertices.Count);
    }

    [Fact]
    public void FenceOnStone_CullsOnlyCoveredBottom()
    {
        var (reg, world, chunk, fence, stone) = Setup();
        chunk.Set(5, 4, 5, stone);
        chunk.Set(5, 5, 5, fence);
        Assert.Equal(44, Build(world, reg).Vertices.Count);
    }

    [Fact]
    public void OpaqueShapeBlock_DoesNotHideNeighbourFace()
    {
        var (reg, world, chunk, fence, stone) = Setup(fenceOpaque: true);
        chunk.Set(5, 5, 5, stone);
        chunk.Set(6, 5, 5, fence);
        Assert.Equal(48, Build(world, reg).Vertices.Count);
    }

    [Fact]
    public void NonOpaqueWithoutShape_EmitsFaces_NeighbourKeepsItsFace()
    {
        var reg = new BlockRegistry();
        var stone = reg.Register(new BlockDefinition("t:stone", true, default));
        var glass = reg.Register(new BlockDefinition("t:glass", false, default));
        var world = new World(reg);
        var chunk = new Chunk(new ChunkPos(0, 0));
        world.AddChunk(chunk);
        chunk.Set(5, 5, 5, stone);
        chunk.Set(6, 5, 5, glass);
        Assert.Equal(44, Build(world, reg).Vertices.Count); // #158: 石 6 面 + ガラス 5 面
    }
}
