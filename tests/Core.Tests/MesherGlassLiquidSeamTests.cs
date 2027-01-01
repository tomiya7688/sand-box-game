using SandBox.Core;
using Xunit;

namespace Core.Tests;

/// <summary>
/// #158 / #182: 透明ブロック（ガラス・葉）の面、液体どうしの境目、不透明な液体の隣の面が、穴にならないことを確かめる。
/// </summary>
public class MesherGlassLiquidSeamTests
{
    private static string RealModsRoot()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null && !File.Exists(Path.Combine(dir.FullName, "project.godot"))) dir = dir.Parent;
        Assert.NotNull(dir);
        return Path.Combine(dir!.FullName, "mods");
    }

    private static int CountNormal(IReadOnlyList<Vec3> normals, Vec3 n) => normals.Count(x => x == n);

    // ---- #182: 不透明な液体は固体の面を覆わない ----

    [Fact]
    public void OpaqueLiquid_DoesNotHideNeighbouringSolidFace()
    {
        var reg = new BlockRegistry();
        var stone = reg.Register(new BlockDefinition("t:stone", true, new Color32(200, 100, 50)));
        var magma = reg.Register(new BlockDefinition("t:magma", true, new Color32(255, 90, 20), Liquid: true));
        var world = new World(reg);
        var chunk = new Chunk(new ChunkPos(0, 0));
        chunk.Set(5, 5, 5, stone);
        chunk.Set(6, 5, 5, magma);
        world.AddChunk(chunk);

        var mesh = new ChunkMesher().Build(world, new ChunkPos(0, 0), reg);

        // 石の +x 面（x=6）は、隣が液体でも固体として出る
        var stoneFace = Enumerable.Range(0, mesh.Vertices.Count)
            .Count(i => mesh.Normals[i] == new Vec3(1, 0, 0) && mesh.Vertices[i].X == 6f);
        Assert.Equal(4, stoneFace);
    }

    [Fact]
    public void OpaqueLiquid_SideFacingSolid_IsDrawnByTheSolidFaceOnly()
    {
        var reg = new BlockRegistry();
        var stone = reg.Register(new BlockDefinition("t:stone", true, new Color32(200, 100, 50)));
        var magma = reg.Register(new BlockDefinition("t:magma", true, new Color32(255, 90, 20), Liquid: true));
        var world = new World(reg);
        var chunk = new Chunk(new ChunkPos(0, 0));
        chunk.Set(5, 5, 5, stone);
        chunk.Set(6, 5, 5, magma);
        world.AddChunk(chunk);

        var w = new ChunkMesher().Build(world, new ChunkPos(0, 0), reg).Water;

        // 液体の -x 側面（隣は石）は、石の +x 面が同じ場所を描くので水の側には出ない（二重に描かない）
        var side = Enumerable.Range(0, w.Vertices.Count)
            .Count(i => w.Normals[i] == new Vec3(-1, 0, 0) && w.Vertices[i].X == 6f);
        Assert.Equal(0, side);
    }
}
