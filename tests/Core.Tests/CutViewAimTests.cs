using SandBox.Core;
using Xunit;

namespace Core.Tests;

/// <summary>#76: 断面ビューで隠したブロックは、視線判定（狙い・設置・操作）に当たらない。データは変えない。</summary>
public class CutViewAimTests
{
    private static (World world, ushort stone) Make(params (int x, int y, int z)[] blocks)
    {
        var reg = new BlockRegistry();
        var stone = reg.Register(new BlockDefinition("base:stone", true, default));
        var world = new World(reg);
        var chunk = new Chunk(new ChunkPos(0, 0));
        foreach (var (x, y, z) in blocks) chunk.Set(x, y, z, stone);
        world.AddChunk(chunk);
        return (world, stone);
    }

    private static bool Solid(ushort id) => id != 0;

    [Fact]
    public void Hides_IsTrueOnlyAboveTheLevel()
    {
        var cut = new CutView();
        Assert.False(cut.Hides(new WorldPos(0, 200, 0)));   // 断面なしでは何も隠さない

        cut.Toggle(5);
        Assert.False(cut.Hides(new WorldPos(0, 5, 0)));     // 段そのものは見える
        Assert.True(cut.Hides(new WorldPos(0, 6, 0)));
    }

    [Fact]
    public void Cast_SkipsHiddenBlocks_AndHitsTheVisibleOneBelow()
    {
        // 上の (0,8,0) は断面（段 5）より上で隠れている。視線はそれを飛ばし、段 5 の (0,5,0) に当たる
        var (world, _) = Make((0, 8, 0), (0, 5, 0));
        var cut = new CutView();
        cut.Toggle(5);

        var hit = VoxelRaycast.Cast(world, new Vec3(0.5f, 10.5f, 0.5f), new Vec3(0, -1, 0), 20, Solid, cut);

        Assert.NotNull(hit);
        Assert.Equal(new WorldPos(0, 5, 0), hit!.Value.Block);
    }

    [Fact]
    public void Cast_WithoutCut_StillHitsTheTopBlock()
    {
        // 断面なしなら従来どおり一番上のブロックに当たる（変更の影響がないこと）
        var (world, _) = Make((0, 8, 0), (0, 5, 0));

        var hit = VoxelRaycast.Cast(world, new Vec3(0.5f, 10.5f, 0.5f), new Vec3(0, -1, 0), 20, Solid, null);

        Assert.Equal(new WorldPos(0, 8, 0), hit!.Value.Block);
    }

    [Fact]
    public void Cast_ReturnsNull_WhenOnlyHiddenBlocksAreInTheWay()
    {
        var (world, _) = Make((0, 8, 0));
        var cut = new CutView();
        cut.Toggle(5);

        var hit = VoxelRaycast.Cast(world, new Vec3(0.5f, 10.5f, 0.5f), new Vec3(0, -1, 0), 20, Solid, cut);

        Assert.Null(hit);
    }

    [Fact]
    public void Cast_FromInsideAHiddenBlock_DoesNotReturnTheHiddenBlock()
    {
        // 視点が隠れたブロックの中にあっても、そのブロックは狙いに出さない（体の中への設置を防ぐ判定も働かない）
        var (world, _) = Make((0, 8, 0));
        var cut = new CutView();
        cut.Toggle(5);

        var hit = VoxelRaycast.Cast(world, new Vec3(0.5f, 8.5f, 0.5f), new Vec3(1, 0, 0), 20, Solid, cut);

        Assert.Null(hit);
    }

    [Fact]
    public void Cast_VisibleBlockBelowTheLevel_IsStillHitSideways()
    {
        // 断面の内側（段より下）のブロックは、従来どおり横から当たる
        var (world, _) = Make((5, 3, 0));
        var cut = new CutView();
        cut.Toggle(5);

        var hit = VoxelRaycast.Cast(world, new Vec3(0.5f, 3.5f, 0.5f), new Vec3(1, 0, 0), 20, Solid, cut);

        Assert.Equal(new WorldPos(5, 3, 0), hit!.Value.Block);
    }

    [Fact]
    public void Cast_DoesNotChangeTheWorldData()
    {
        var (world, stone) = Make((0, 8, 0));
        var cut = new CutView();
        cut.Toggle(5);

        VoxelRaycast.Cast(world, new Vec3(0.5f, 10.5f, 0.5f), new Vec3(0, -1, 0), 20, Solid, cut);

        Assert.Equal(stone, world.GetBlock(new WorldPos(0, 8, 0)));
    }
}
