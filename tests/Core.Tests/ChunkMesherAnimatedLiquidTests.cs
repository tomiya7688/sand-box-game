using SandBox.Core;
using Xunit;

namespace Core.Tests;

/// <summary>#489: アニメーションする液体の隣で、静止した水と固体の面が正しく出るか。</summary>
public class ChunkMesherAnimatedLiquidTests
{
    private const float Eps = 1e-5f;

    [Fact]
    public void StaticWater_BelowAnimatedLiquid_KeepsItsTopFace()
    {
        var reg = new BlockRegistry();
        var water = reg.Register(new BlockDefinition("t:water", false, new Color32(132, 204, 196), Liquid: true));
        var animLiquid = reg.Register(new BlockDefinition("t:anim_liquid", false, new Color32(132, 204, 196), Liquid: true));
        var world = new World(reg);
        var chunk = new Chunk(new ChunkPos(0, 0));
        chunk.Set(5, 5, 5, water);
        chunk.Set(5, 6, 5, animLiquid);
        world.AddChunk(chunk);

        var mesh = new ChunkMesher().Build(world, new ChunkPos(0, 0), reg, new HashSet<ushort> { animLiquid });

        // 上のマスは描画側（AnimatedBlockNode）が描くので、静止した水の上面は残る（上が水として描かれないため）
        var topNormal = new Vec3(0, 1, 0);
        var topY = new List<float>();
        for (int i = 0; i < mesh.Water.Vertices.Count; i++)
            if (mesh.Water.Normals[i] == topNormal) topY.Add(mesh.Water.Vertices[i].Y);

        Assert.Equal(4, topY.Count);
        foreach (var y in topY)
            Assert.True(MathF.Abs(y - (5 + 0.875f)) < Eps, $"top face y expected {5 + 0.875f}, actual {y}");
    }

    [Fact]
    public void StaticWater_UnderAnimatedLiquid_SideFacesKeepTheirSurfaceHeight()
    {
        var reg = new BlockRegistry();
        var water = reg.Register(new BlockDefinition("t:water", false, new Color32(132, 204, 196), Liquid: true));
        var animLiquid = reg.Register(new BlockDefinition("t:anim_liquid", false, new Color32(132, 204, 196), Liquid: true));
        var world = new World(reg);
        var chunk = new Chunk(new ChunkPos(0, 0));
        chunk.Set(5, 5, 5, water);
        chunk.Set(5, 6, 5, animLiquid);
        world.AddChunk(chunk);

        var mesh = new ChunkMesher().Build(world, new ChunkPos(0, 0), reg, new HashSet<ushort> { animLiquid });

        // 上がアニメーションする液体でも、水の側面は持ち上がらず（y+1.0 にならず）水面の高さ 0.875 で止まる（#489）
        var sideTops = new List<float>();
        for (int i = 0; i < mesh.Water.Vertices.Count; i++)
            if (mesh.Water.Normals[i].Y == 0f) sideTops.Add(mesh.Water.Vertices[i].Y);

        Assert.Equal(4 * 4, sideTops.Count);
        foreach (var y in sideTops)
            Assert.True(y < 5 + 0.9f, $"side top corner lifted to {y}, expected about {5 + 0.875f}");
    }

    [Fact]
    public void StackedSameAnimatedLiquid_EmitsNoWaterGeometry_SoNoCornerIsLifted()
    {
        // 同じ ID でアニメーションする液体の積み重ね（#489 の 2・3）。水として描かないので、水のメッシュに角が出ない
        var reg = new BlockRegistry();
        var animLiquid = reg.Register(new BlockDefinition("t:anim_liquid", false, new Color32(132, 204, 196), Liquid: true));
        var world = new World(reg);
        var chunk = new Chunk(new ChunkPos(0, 0));
        chunk.Set(5, 5, 5, animLiquid);
        chunk.Set(5, 6, 5, animLiquid);
        world.AddChunk(chunk);

        var mesh = new ChunkMesher().Build(world, new ChunkPos(0, 0), reg, new HashSet<ushort> { animLiquid });

        Assert.Empty(mesh.Water.Vertices);
    }

    [Fact]
    public void SolidBlock_BesideAnimatedLiquid_KeepsItsFaceTowardIt()
    {
        var reg = new BlockRegistry();
        var stone = reg.Register(new BlockDefinition("t:stone", true, new Color32(200, 100, 50)));
        var animLiquid = reg.Register(new BlockDefinition("t:anim_liquid", false, new Color32(132, 204, 196), Liquid: true));
        var world = new World(reg);
        var chunk = new Chunk(new ChunkPos(0, 0));
        chunk.Set(5, 5, 5, stone);
        chunk.Set(6, 5, 5, animLiquid);
        world.AddChunk(chunk);

        var mesh = new ChunkMesher().Build(world, new ChunkPos(0, 0), reg, new HashSet<ushort> { animLiquid });

        // 石の 6 面すべてが出る（動く液体は面を隠さない）
        Assert.Equal(6 * 4, mesh.Vertices.Count);
        Assert.Contains(new Vec3(1, 0, 0), mesh.Normals);
    }
}
