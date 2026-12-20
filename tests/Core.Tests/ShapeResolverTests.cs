using SandBox.Core;
using Xunit;

namespace Core.Tests;

public class ShapeResolverTests
{
    private static readonly Box C = new(new Vec3(0.375f, 0, 0.375f), new Vec3(0.625f, 1, 0.625f));
    private static readonly Box E = new(new Vec3(0.625f, 0, 0.4375f), new Vec3(1, 1, 0.5625f));
    private static readonly Box W = new(new Vec3(0, 0, 0.4375f), new Vec3(0.375f, 1, 0.5625f));

    private static BlockShape FenceShape(string group = "fence") => new(group, false, C, new[]
    {
        new ShapeArm(new ArmCondition("fence", Direction.North, null), new Box(new Vec3(0.4375f, 0, 0), new Vec3(0.5625f, 1, 0.375f))),
        new ShapeArm(new ArmCondition("fence", Direction.South, null), new Box(new Vec3(0.4375f, 0, 0.625f), new Vec3(0.5625f, 1, 1))),
        new ShapeArm(new ArmCondition("fence", Direction.East, null), E),
        new ShapeArm(new ArmCondition("fence", Direction.West, null), W),
    });

    private static (BlockRegistry reg, World world, Chunk chunk, ushort fence, ushort pane, ushort stone) Setup()
    {
        var reg = new BlockRegistry();
        var fence = reg.Register(new BlockDefinition("t:fence", false, default, null, FenceShape()));
        var pane = reg.Register(new BlockDefinition("t:pane", false, default, null, FenceShape("pane")));
        var stone = reg.Register(new BlockDefinition("t:stone", true, default));
        var world = new World(reg);
        var chunk = new Chunk(new ChunkPos(0, 0));
        world.AddChunk(chunk);
        return (reg, world, chunk, fence, pane, stone);
    }

    [Fact]
    public void Alone_ReturnsCenterOnly()
    {
        var (reg, world, chunk, fence, _, _) = Setup();
        chunk.Set(5, 5, 5, fence);
        Assert.Equal(new[] { C }, ShapeResolver.Resolve(world, new WorldPos(5, 5, 5), reg));
    }

    [Fact]
    public void HiddenNeighbour_IsTreatedAsAir_SoNoArm()
    {
        // #5: 移動中に隠したマス（移動先）は空気として扱う。ChunkMesher の面と同じ規則。
        var (reg, world, chunk, fence, _, _) = Setup();
        chunk.Set(5, 5, 5, fence);
        chunk.Set(6, 5, 5, fence);
        var hidden = new HashSet<WorldPos> { new WorldPos(6, 5, 5) };
        Assert.Equal(new[] { C }, ShapeResolver.Resolve(world, new WorldPos(5, 5, 5), reg, hidden));
    }

    [Fact]
    public void NoHiddenSet_DefaultsToCurrentBehaviour()
    {
        var (reg, world, chunk, fence, _, _) = Setup();
        chunk.Set(5, 5, 5, fence);
        chunk.Set(6, 5, 5, fence);
        Assert.Equal(new[] { C, E }, ShapeResolver.Resolve(world, new WorldPos(5, 5, 5), reg));
    }

    [Fact]
    public void SameGroupNeighbour_AddsArm()
    {
        var (reg, world, chunk, fence, _, _) = Setup();
        chunk.Set(5, 5, 5, fence);
        chunk.Set(6, 5, 5, fence);
        Assert.Equal(new[] { C, E }, ShapeResolver.Resolve(world, new WorldPos(5, 5, 5), reg));
        Assert.Equal(new[] { C, W }, ShapeResolver.Resolve(world, new WorldPos(6, 5, 5), reg));
    }

    [Fact]
    public void OtherGroup_NoArm()
    {
        var (reg, world, chunk, fence, pane, _) = Setup();
        chunk.Set(5, 5, 5, fence);
        chunk.Set(6, 5, 5, pane);
        Assert.Equal(new[] { C }, ShapeResolver.Resolve(world, new WorldPos(5, 5, 5), reg));
    }

    [Fact]
    public void UnloadedNeighbour_NotConnected()
    {
        var (reg, world, chunk, fence, _, _) = Setup();
        chunk.Set(15, 5, 5, fence);
        Assert.Equal(new[] { C }, ShapeResolver.Resolve(world, new WorldPos(15, 5, 5), reg));

        var east = new Chunk(new ChunkPos(1, 0));
        east.Set(0, 5, 5, fence);
        world.AddChunk(east);
        Assert.Equal(new[] { C, E }, ShapeResolver.Resolve(world, new WorldPos(15, 5, 5), reg));
    }

    [Fact]
    public void BlockWithoutShape_ReturnsEmpty()
    {
        var (reg, world, chunk, _, _, stone) = Setup();
        chunk.Set(5, 5, 5, stone);
        Assert.Empty(ShapeResolver.Resolve(world, new WorldPos(5, 5, 5), reg));
    }
}
