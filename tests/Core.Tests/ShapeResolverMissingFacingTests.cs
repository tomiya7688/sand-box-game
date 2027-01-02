using SandBox.Core;
using Xunit;

namespace Core.Tests;

// Issue #72 項目 2: 向きを持つ隣の向きの記録が無いとき、North とみなして条件を満たさせない。
// 向きの行の欠落は読み込みで拒否する（ChunkSerializerFacingRecordTests）。
public class ShapeResolverMissingFacingTests
{
    private static readonly Box C = new(new Vec3(0.375f, 0, 0.375f), new Vec3(0.625f, 1, 0.625f));
    private static readonly Box P = new(new Vec3(0.625f, 0, 0.4375f), new Vec3(1, 1, 0.5625f));

    [Fact]
    public void FacingNeighbourWithoutFacingRecord_DoesNotSatisfyFacingArm()
    {
        var shape = new BlockShape("stairs", true, C, new[]
        {
            new ShapeArm(new ArmCondition("stairs", Direction.East, Facing.North), P),
        });
        var reg = new BlockRegistry();
        var id = reg.Register(new BlockDefinition("t:stairs", false, default, null, shape));
        var world = new World(reg);
        var chunk = new Chunk(new ChunkPos(0, 0));
        world.AddChunk(chunk);
        chunk.Set(5, 5, 5, id);
        chunk.SetFacing(5, 5, 5, Facing.North);
        chunk.Set(6, 5, 5, id); // 隣は向きの記録が無い

        Assert.Equal(new[] { C }, ShapeResolver.Resolve(world, new WorldPos(5, 5, 5), reg));
    }

    [Fact]
    public void OwnFacingMissing_FallsBackToNorth_AndWarns()
    {
        // 中心に無く、片側（北西の角）へ寄った箱。回すと 4 つの向きで別の位置になるので、
        // North（回転なし）と回転後を区別できる。
        var offset = new Box(new Vec3(0, 0, 0), new Vec3(0.5f, 1, 0.25f));
        var shape = new BlockShape("stairs", true, offset, Array.Empty<ShapeArm>());
        var reg = new BlockRegistry();
        var id = reg.Register(new BlockDefinition("t:stairs", false, default, null, shape));
        var world = new World(reg);
        var chunk = new Chunk(new ChunkPos(0, 0));
        world.AddChunk(chunk);
        chunk.Set(5, 5, 5, id); // 自分の向きの記録を書かない
        var warnings = new List<string>();

        var parts = ShapeResolver.Resolve(world, new WorldPos(5, 5, 5), reg, null, warnings);

        // North（回転なし）で描く: x 0〜0.5, z 0〜0.25 のまま
        Assert.Equal(new[] { new Box(new Vec3(0, 0, 0), new Vec3(0.5f, 1, 0.25f)) }, parts);
        Assert.Single(warnings);
    }
}
