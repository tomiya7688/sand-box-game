using SandBox.Core;
using Xunit;

namespace Core.Tests;

// Issue #72 項目 2: 向きを持つ形の、自分自身の向きの記録が無いとき、North として描くが警告を 1 件出す（黙って North にしない）。
public class ShapeResolverOwnFacingTests
{
    private static readonly Box C = new(new Vec3(0.375f, 0, 0.375f), new Vec3(0.625f, 1, 0.625f));

    [Fact]
    public void OwnFacingMissing_DrawsAsNorthAndReportsOneWarning()
    {
        var shape = new BlockShape("door", true, C, Array.Empty<ShapeArm>());
        var reg = new BlockRegistry();
        var id = reg.Register(new BlockDefinition("t:door", false, default, null, shape));
        var world = new World(reg);
        var chunk = new Chunk(new ChunkPos(0, 0));
        world.AddChunk(chunk);
        chunk.Set(5, 5, 5, id); // 向きの記録を書かない

        var warnings = new List<string>();
        var parts = ShapeResolver.Resolve(world, new WorldPos(5, 5, 5), reg, null, warnings);

        Assert.Equal(new[] { C }, parts);
        Assert.Single(warnings);
    }

    [Fact]
    public void OwnFacingPresent_NoWarning()
    {
        var shape = new BlockShape("door", true, C, Array.Empty<ShapeArm>());
        var reg = new BlockRegistry();
        var id = reg.Register(new BlockDefinition("t:door", false, default, null, shape));
        var world = new World(reg);
        var chunk = new Chunk(new ChunkPos(0, 0));
        world.AddChunk(chunk);
        chunk.Set(5, 5, 5, id);
        chunk.SetFacing(5, 5, 5, Facing.North);

        var warnings = new List<string>();
        ShapeResolver.Resolve(world, new WorldPos(5, 5, 5), reg, null, warnings);

        Assert.Empty(warnings);
    }
}
