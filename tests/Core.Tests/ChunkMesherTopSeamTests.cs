using SandBox.Core;
using Xunit;

namespace Core.Tests;

// #28 方針 (b): 草（上面）の隣り合う四角は、境界で重なり、隙間（継ぎ目）が無いこと。
public class ChunkMesherTopSeamTests
{
    private static (float Min, float Max) TopBounds(MeshData mesh, int x, int y, int z, bool alongX)
    {
        float min = float.MaxValue, max = float.MinValue;
        var up = new Vec3(0, 1, 0);
        for (int i = 0; i < mesh.Vertices.Count; i++)
        {
            var v = mesh.Vertices[i];
            if (mesh.Normals[i] != up || v.Y != y + 1) continue;
            // 自分のマスの上面の頂点だけを拾う（隣のマスの頂点は除く）
            if (v.X < x - 0.1f || v.X > x + 1.1f || v.Z < z - 0.1f || v.Z > z + 1.1f) continue;
            float t = alongX ? v.X : v.Z;
            min = Math.Min(min, t);
            max = Math.Max(max, t);
        }
        return (min, max);
    }

    private static MeshData Build(params (int X, int Z)[] cells)
    {
        var reg = new BlockRegistry();
        var stone = reg.Register(new BlockDefinition("base:stone", true, default));
        var world = new World(reg);
        var chunk = new Chunk(new ChunkPos(0, 0));
        foreach (var (x, z) in cells) chunk.Set(x, 5, z, stone);
        world.AddChunk(chunk);
        return new ChunkMesher().Build(world, new ChunkPos(0, 0), reg);
    }

    [Fact]
    public void AdjacentTopFaces_AlongX_OverlapWithoutGap()
    {
        var mesh = Build((5, 5), (6, 5));
        var a = TopBounds(mesh, 5, 5, 5, alongX: true);
        var b = TopBounds(mesh, 6, 5, 5, alongX: true);
        // 境界 x=6 で、A の上面が B の上面へ重なる（隙間が無い）
        Assert.True(a.Max > b.Min, $"隙間がある: A.max={a.Max}, B.min={b.Min}");
        Assert.True(a.Max - 6f < 0.01f, $"広げすぎ: A.max={a.Max}");
    }

    [Fact]
    public void AdjacentTopFaces_AlongZ_OverlapWithoutGap()
    {
        var mesh = Build((5, 5), (5, 6));
        var a = TopBounds(mesh, 5, 5, 5, alongX: false);
        var b = TopBounds(mesh, 5, 5, 6, alongX: false);
        Assert.True(a.Max > b.Min, $"隙間がある: A.max={a.Max}, B.min={b.Min}");
        Assert.True(a.Max - 6f < 0.01f, $"広げすぎ: A.max={a.Max}");
    }
}
