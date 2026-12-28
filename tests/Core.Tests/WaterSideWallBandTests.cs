using SandBox.Core;
using Xunit;

namespace Core.Tests;

public class WaterSideWallBandTests
{
    private const float Eps = 1e-5f;

    private static (BlockRegistry reg, World world, Chunk chunk, ushort water) Setup()
    {
        var reg = new BlockRegistry();
        reg.Register(new BlockDefinition("t:stone", true, new Color32(200, 100, 50)));
        var water = reg.Register(new BlockDefinition("t:water", false, new Color32(132, 204, 196), Liquid: true));
        var world = new World(reg);
        var chunk = new Chunk(new ChunkPos(0, 0));
        world.AddChunk(chunk);
        return (reg, world, chunk, water);
    }

    private static MeshData Build(World w, BlockRegistry r) =>
        new ChunkMesher().Build(w, new ChunkPos(0, 0), r);

    /// <summary>水メッシュの頂点のうち、法線が normal に一致するものの位置。</summary>
    private static List<Vec3> WaterVerticesWithNormal(WaterMeshData w, Vec3 normal)
    {
        var list = new List<Vec3>();
        for (int i = 0; i < w.Vertices.Count; i++)
            if (w.Normals[i] == normal) list.Add(w.Vertices[i]);
        return list;
    }

    [Fact]
    public void HigherColumnBesideLowerNeighbour_SideWallInBandAboveNeighbourSurface_IsEmitted()
    {
        // 列 x=8 は y=60, 61 に水、隣の列 x=9 は y=59 に水（1 段低い）。空気はそれ以外
        var (reg, world, chunk, water) = Setup();
        chunk.Set(8, 60, 8, water);
        chunk.Set(8, 61, 8, water);
        chunk.Set(9, 59, 8, water);
        var mesh = Build(world, reg);
        var w = mesh.Water;

        // (8,60,8) の +x 面が x=9 の平面に、y 60..61 の範囲で描かれること（隙間を塞ぐ側面）。
        // 法線 +x の頂点のうち x=9 にあり y が 60..61 の範囲のものを集め、
        // その範囲の下端 (60) と上端 (61) の両方に届いていることを確かめる
        var wall = WaterVerticesWithNormal(w, new Vec3(1, 0, 0))
            .Where(v => MathF.Abs(v.X - 9f) < Eps && v.Y >= 60f - Eps && v.Y <= 61f + Eps)
            .ToList();
        float minY = wall.Count > 0 ? wall.Min(v => v.Y) : float.NaN;
        float maxY = wall.Count > 0 ? wall.Max(v => v.Y) : float.NaN;
        Assert.True(wall.Count > 0 && minY <= 60f + Eps && maxY >= 61f - Eps,
            "x=9, 法線 +x, y 60..61 の側面が描かれていない（隙間が塞がらない）: " +
            $"該当頂点 {wall.Count} 個, y 範囲 [{minY}, {maxY}], " +
            "全 +x 法線頂点: " + string.Join(", ", WaterVerticesWithNormal(w, new Vec3(1, 0, 0)).Select(v => v.ToString())));
    }
}
