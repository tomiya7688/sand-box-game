using SandBox.Core;
using Xunit;

namespace Core.Tests;

public class StairsShapeTests
{
    private static Box B(float x0, float y0, float z0, float x1, float y1, float z1) =>
        new(new Vec3(x0, y0, z0), new Vec3(x1, y1, z1));

    private static readonly Box S = B(0, 0, 0, 1, 0.5f, 1);
    private static readonly Box T = B(0, 0.5f, 0, 1, 1, 0.5f);
    private static readonly Box QE = B(0.5f, 0.5f, 0.5f, 1, 1, 1);
    private static readonly Box QW = B(0, 0.5f, 0.5f, 0.5f, 1, 1);

    private static BlockShape StairShape() => new("stairs", true, S, new[]
    {
        new ShapeArm(null, T),
        new ShapeArm(new ArmCondition("stairs", Direction.South, Facing.East), QE),
        new ShapeArm(new ArmCondition("stairs", Direction.South, Facing.West), QW),
    });

    private static (BlockRegistry reg, World world, ushort stairs, ushort wall) Setup()
    {
        var reg = new BlockRegistry();
        var stairs = reg.Register(new BlockDefinition("t:stairs", true, default, null, StairShape()));
        var wall = reg.Register(new BlockDefinition("t:wall", false, default, null,
            new BlockShape("wall", false, S, Array.Empty<ShapeArm>())));
        var world = new World(reg);
        world.AddChunk(new Chunk(new ChunkPos(0, 0)));
        return (reg, world, stairs, wall);
    }

    private static readonly WorldPos P = new(5, 5, 5);

    private static IReadOnlyList<Box> Resolve(Facing self, WorldPos? neighbour, ushort? id, Facing nf, bool store = true)
    {
        var (reg, world, stairs, wall) = Setup();
        if (store) world.SetBlock(P, stairs, self); else world.SetBlock(P, stairs);
        if (neighbour is { } n) world.SetBlock(n, id == 1 ? stairs : wall, nf);
        return ShapeResolver.Resolve(world, P, reg);
    }

    // helper: ids are not known before Setup, so use 1 = stairs, anything else = wall
    private static IReadOnlyList<Box> Run(Facing self, WorldPos? n, bool neighbourIsStairs, Facing nf)
        => Resolve(self, n, neighbourIsStairs ? (ushort)1 : (ushort)0, nf);

    [Fact] public void North_Alone_Straight() =>
        Assert.Equal(new[] { S, T }, Run(Facing.North, null, true, Facing.North));

    [Fact] public void North_SouthStairsEast_InnerCornerQE() =>
        Assert.Equal(new[] { S, T, QE }, Run(Facing.North, new WorldPos(5, 5, 6), true, Facing.East));

    [Fact] public void North_SouthStairsWest_InnerCornerQW() =>
        Assert.Equal(new[] { S, T, QW }, Run(Facing.North, new WorldPos(5, 5, 6), true, Facing.West));

    [Theory]
    [InlineData(Facing.North)]
    [InlineData(Facing.South)]
    public void North_SouthStairsNorthOrSouth_Straight(Facing nf) =>
        Assert.Equal(new[] { S, T }, Run(Facing.North, new WorldPos(5, 5, 6), true, nf));

    [Fact] public void North_NorthStairsEast_NoOuterCorner() =>
        Assert.Equal(new[] { S, T }, Run(Facing.North, new WorldPos(5, 5, 4), true, Facing.East));

    [Fact] public void North_SouthWall_Straight() =>
        Assert.Equal(new[] { S, T }, Run(Facing.North, new WorldPos(5, 5, 6), false, Facing.North));

    [Fact] public void East_WestStairsSouth_RotatedInnerCorner() =>
        Assert.Equal(new[] { S, B(0.5f, 0.5f, 0, 1, 1, 1), B(0, 0.5f, 0.5f, 0.5f, 1, 1) },
            Run(Facing.East, new WorldPos(4, 5, 5), true, Facing.South));

    [Fact] public void UnstoredFacing_TreatedAsNorth() =>
        Assert.Equal(new[] { S, T }, Resolve(Facing.North, null, 1, Facing.North, store: false));

    [Fact] public void Rotation_SouthAndWest_RotatePartsByFacing()
    {
        // South = 2 turns: (x,z)->(1-x,1-z)
        Assert.Equal(new[] { S, B(0, 0.5f, 0.5f, 1, 1, 1) }, Run(Facing.South, null, true, Facing.North));
        // West = 3 turns
        Assert.Equal(new[] { S, B(0, 0.5f, 0, 0.5f, 1, 1) }, Run(Facing.West, null, true, Facing.North));
    }
}
