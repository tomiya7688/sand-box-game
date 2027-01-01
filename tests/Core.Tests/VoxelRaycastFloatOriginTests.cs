using SandBox.Core;
using Xunit;

namespace Core.Tests;

/// <summary>Issue #528: 視線の始点は float（Vec3）なので、2^24 付近の座標は float に丸まった値で判定する。</summary>
public class VoxelRaycastFloatOriginTests
{
    // Issue #528: 始点は float（Vec3）なので、2^24 付近では 16777215.9f が float 上で 16777216f になる。
    // Ruling: 期待値を float 基準に揃える（始点を double にする API 変更はしない）。float の整数精度は 2^24 までなので、
    // 保存できる座標の上限（±3e7、#90）に近い所では 1 ブロックのずれが起きうる、と受け入れる。
    [Fact]
    public void Raycast_FloatOriginNearTwoPow24_MapsToFloatRoundedCell()
    {
        var reg = new BlockRegistry();
        var stone = reg.Register(new BlockDefinition("base:stone", true, default));
        var world = new World(reg);
        var chunk = new Chunk(new ChunkPos(1 << 20, 0)); // 原点 x = 2^24 = 16777216
        chunk.Set(0, 0, 0, stone);
        world.AddChunk(chunk);

        float origin = 16777215.9f; // float 上では 16777216f（2^24）
        Assert.Equal(16777216f, origin);
        var hit = VoxelRaycast.Cast(world, new Vec3(origin, 0.5f, 0.5f), new Vec3(1, 0, 0), 2f, id => id != 0);
        Assert.NotNull(hit);
        Assert.Equal(new WorldPos(16777216, 0, 0), hit!.Value.Block);
    }
}
