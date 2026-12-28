using SandBox.Core;
using Xunit;

namespace Core.Tests;

/// <summary>#489: 同じ液体が積まれたとき、見えている水の面が隠されないか。</summary>
public class WaterFaceVisibilityTests
{
    private const float Eps = 1e-5f;

    private static (BlockRegistry reg, World world, Chunk chunk, ushort water, ushort animLiquid) Setup()
    {
        var reg = new BlockRegistry();
        var water = reg.Register(new BlockDefinition("t:water", false, new Color32(132, 204, 196), Liquid: true));
        var animLiquid = reg.Register(new BlockDefinition("t:anim_liquid", false, new Color32(132, 204, 196), Liquid: true));
        var world = new World(reg);
        var chunk = new Chunk(new ChunkPos(0, 0));
        world.AddChunk(chunk);
        return (reg, world, chunk, water, animLiquid);
    }

    private static WaterMeshData Water(World world, BlockRegistry reg, params ushort[] animated) =>
        new ChunkMesher().Build(world, new ChunkPos(0, 0), reg, new HashSet<ushort>(animated)).Water;

    private static int CountNormal(WaterMeshData w, Vec3 n) => w.Normals.Count(x => x == n);

    [Fact]
    public void TwoCellWaterColumn_EmitsUpperTopAndSideFacesToAir()
    {
        var (reg, world, chunk, water, _) = Setup();
        chunk.Set(5, 5, 5, water);
        chunk.Set(5, 6, 5, water);

        var w = Water(world, reg);

        // 上のマスの上面だけが出る（下のマスの上面は、上の同じ液体に隠れる）
        var topY = new List<float>();
        for (int i = 0; i < w.Vertices.Count; i++)
            if (w.Normals[i] == new Vec3(0, 1, 0)) topY.Add(w.Vertices[i].Y);
        Assert.Equal(4, topY.Count);
        foreach (var y in topY)
            Assert.True(MathF.Abs(y - (6 + 0.875f)) < Eps, $"top face y expected {6 + 0.875f}, actual {y}");

        // 側面は、空気に面した 2 マス分すべてが出る（4 方向 × 2 マス）
        foreach (var n in new[] { new Vec3(1, 0, 0), new Vec3(-1, 0, 0), new Vec3(0, 0, 1), new Vec3(0, 0, -1) })
            Assert.Equal(8, CountNormal(w, n));

        // 下面は出さない。合計は 上面 4 + 側面 32 頂点
        Assert.Equal(0, CountNormal(w, new Vec3(0, -1, 0)));
        Assert.Equal(36, w.Vertices.Count);
    }

    [Fact]
    public void TwoCellWaterColumn_UnderAnimatedLiquid_KeepsLowerTopAndSideFaces()
    {
        var (reg, world, chunk, water, animLiquid) = Setup();
        chunk.Set(5, 5, 5, water);
        chunk.Set(5, 6, 5, animLiquid);

        var w = Water(world, reg, animLiquid);

        // アニメーションする液体は水として描かれないので、下の水の上面は残る（#489）
        var topY = new List<float>();
        for (int i = 0; i < w.Vertices.Count; i++)
            if (w.Normals[i] == new Vec3(0, 1, 0)) topY.Add(w.Vertices[i].Y);
        Assert.Equal(4, topY.Count);
        foreach (var y in topY)
            Assert.True(MathF.Abs(y - (5 + 0.875f)) < Eps, $"top face y expected {5 + 0.875f}, actual {y}");

        // 側面は 4 方向とも出る
        foreach (var n in new[] { new Vec3(1, 0, 0), new Vec3(-1, 0, 0), new Vec3(0, 0, 1), new Vec3(0, 0, -1) })
            Assert.Equal(4, CountNormal(w, n));
    }
}
