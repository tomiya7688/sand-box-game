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

    // ---- #158: 実の mods/base のガラス・葉は、1 つだけでも 6 面出る ----

    [Theory]
    [InlineData("base:glass")]
    [InlineData("base:leaves")]
    public void RealBaseTransparentBlock_Alone_EmitsSixFaces(string id)
    {
        var report = new LoadReport();
        var reg = new BlockRegistry();
        new ModLoader(reg, new ItemRegistry(), report, new BehaviorRegistry(), new AnimationRegistry()).LoadMods(RealModsRoot());
        Assert.True(reg.TryIdOf(id, out var blockId), $"{id} が登録されていません");

        var world = new World(reg);
        var chunk = new Chunk(new ChunkPos(0, 0));
        chunk.Set(5, 5, 5, blockId);
        world.AddChunk(chunk);

        var mesh = new ChunkMesher().Build(world, new ChunkPos(0, 0), reg);
        Assert.Equal(6 * 4, mesh.Vertices.Count);
    }

    // ---- #158: 液体の上に別の液体があるとき、境目に面が残る ----

    [Fact]
    public void WaterBelowDifferentLiquid_SeamIsClosedByUpperBottom()
    {
        var reg = new BlockRegistry();
        var water = reg.Register(new BlockDefinition("t:water", false, new Color32(132, 204, 196), Liquid: true));
        var oil = reg.Register(new BlockDefinition("t:oil", false, new Color32(40, 30, 20), Liquid: true));
        var world = new World(reg);
        var chunk = new Chunk(new ChunkPos(0, 0));
        chunk.Set(5, 5, 5, water);
        chunk.Set(5, 6, 5, oil);
        world.AddChunk(chunk);

        var w = new ChunkMesher().Build(world, new ChunkPos(0, 0), reg).Water;

        // 上の液体（油）の下面が、境目 y=6 に出る
        var bottoms = Enumerable.Range(0, w.Vertices.Count)
            .Where(i => w.Normals[i] == new Vec3(0, -1, 0)).Select(i => w.Vertices[i]).ToList();
        Assert.Equal(4, bottoms.Count);
        Assert.All(bottoms, v => Assert.Equal(6f, v.Y));
    }

    [Fact]
    public void WaterBelowDifferentLiquid_LowerSideReachesSeam_NoGapInWall()
    {
        var reg = new BlockRegistry();
        var water = reg.Register(new BlockDefinition("t:water", false, new Color32(132, 204, 196), Liquid: true));
        var oil = reg.Register(new BlockDefinition("t:oil", false, new Color32(40, 30, 20), Liquid: true));
        var world = new World(reg);
        var chunk = new Chunk(new ChunkPos(0, 0));
        chunk.Set(5, 5, 5, water);
        chunk.Set(5, 6, 5, oil);
        world.AddChunk(chunk);

        var w = new ChunkMesher().Build(world, new ChunkPos(0, 0), reg).Water;

        // 下の水の +x 側面は、上の液体の下端（y=6）まで伸びる（0.875 で止まると壁に隙間が出る）
        var xSide = Enumerable.Range(0, w.Vertices.Count)
            .Where(i => w.Normals[i] == new Vec3(1, 0, 0) && w.Vertices[i].X == 6f && w.Vertices[i].Y >= 5f)
            .Select(i => w.Vertices[i].Y).ToList();
        Assert.Contains(6f, xSide);
        Assert.DoesNotContain(5.875f, xSide);
    }

    [Fact]
    public void WaterBelowSameLiquid_StillNoInternalFaces()
    {
        var reg = new BlockRegistry();
        var water = reg.Register(new BlockDefinition("t:water", false, new Color32(132, 204, 196), Liquid: true));
        var world = new World(reg);
        var chunk = new Chunk(new ChunkPos(0, 0));
        chunk.Set(5, 5, 5, water);
        chunk.Set(5, 6, 5, water);
        world.AddChunk(chunk);

        var w = new ChunkMesher().Build(world, new ChunkPos(0, 0), reg).Water;

        // 同じ液体の縦の連なりは、内側の面を出さない（下の段の上面なし、上の段の上面 1 + 側面 4 × 2 段 = 9 面 = 36 頂点）
        Assert.Equal(36, w.Vertices.Count);
        Assert.Equal(0, CountNormal(w.Normals, new Vec3(0, -1, 0)));
    }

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
