using SandBox.Core;
using Xunit;

namespace Core.Tests;

// チャンクメッシャーの境界条件を確かめる。失敗するテストは「発見」として残す（ChunkMesher は直さない）。
public class MesherEdgeHuntTests
{
    private static readonly Color32 Gray = new(120, 120, 120);
    private static readonly Color32 Blue = new(30, 60, 200);

    private static Chunk AddChunk(World world, int cx, int cz)
    {
        var c = new Chunk(new ChunkPos(cx, cz));
        world.AddChunk(c);
        return c;
    }

    private static void FillChunk(Chunk c, ushort id)
    {
        for (int y = 0; y < Chunk.Height; y++)
        for (int lz = 0; lz < Chunk.SizeXZ; lz++)
        for (int lx = 0; lx < Chunk.SizeXZ; lx++)
            c.Set(lx, y, lz, id);
    }

    // 四角形 1 枚ずつ（法線と頂点の組）に分ける。Indices は 1 面 6 個。
    private static List<(Vec3 Normal, Vec3[] Verts)> Quads(List<int> indices, List<Vec3> verts, List<Vec3> normals)
    {
        var result = new List<(Vec3, Vec3[])>();
        for (int i = 0; i < indices.Count; i += 6)
        {
            var distinct = indices.Skip(i).Take(6).Distinct().ToArray();
            result.Add((normals[distinct[0]], distinct.Select(k => verts[k]).ToArray()));
        }
        return result;
    }

    private static List<(Vec3 Normal, Vec3[] Verts)> SolidQuads(MeshData m) => Quads(m.Indices, m.Vertices, m.Normals);
    private static List<(Vec3 Normal, Vec3[] Verts)> WaterQuads(MeshData m) =>
        Quads(m.Water.Indices, m.Water.Vertices, m.Water.Normals);

    private static bool AllVerts(Vec3[] verts, Func<Vec3, bool> pred) => verts.All(pred);

    // 1. 石だけで埋まったチャンクを、同じ石の隣接チャンクで囲む → 内側の面は出ない。
    //    残るのは高さの上端（y=255 の上）の 256 枚だけ。y=0 の下は世界の外なので描かない（#294）。
    [Fact]
    public void MesherEdgeHunt_FullSolidChunk_SurroundedBySolid_OnlyTopAndBottomFaces()
    {
        var reg = new BlockRegistry();
        var stone = reg.Register(new BlockDefinition("t:stone", true, Gray));
        var world = new World(reg);
        var center = AddChunk(world, 0, 0);
        FillChunk(center, stone);
        FillChunk(AddChunk(world, 1, 0), stone);
        FillChunk(AddChunk(world, -1, 0), stone);
        FillChunk(AddChunk(world, 0, 1), stone);
        FillChunk(AddChunk(world, 0, -1), stone);

        var mesh = new ChunkMesher().Build(world, new ChunkPos(0, 0), reg);
        var quads = SolidQuads(mesh);

        Assert.Equal(256, quads.Count);
        // 横の面（法線が上下でない）も、内側の面（Y が 0 でも 256 でもない頂点）も無いこと
        Assert.All(quads, q => Assert.True(q.Normal.X == 0f && q.Normal.Z == 0f));
        Assert.All(quads, q => Assert.True(AllVerts(q.Verts, v => v.Y == 0f || v.Y == 256f)));
        Assert.Equal(256, quads.Count(q => q.Normal.Y == 1f));
        Assert.DoesNotContain(quads, q => q.Normal.Y == -1f);
    }

    // 2. 同じ石のチャンクが 1 つだけ（隣は未読み込み＝空気扱い）。境界の面は出て、チャンク内部の面は出ない。
    [Fact]
    public void MesherEdgeHunt_FullSolidChunk_NoNeighbors_BoundaryFacesOnly()
    {
        var reg = new BlockRegistry();
        var stone = reg.Register(new BlockDefinition("t:stone", true, Gray));
        var world = new World(reg);
        var center = AddChunk(world, 0, 0);
        FillChunk(center, stone);

        var quads = SolidQuads(new ChunkMesher().Build(world, new ChunkPos(0, 0), reg));

        // 側面 4 × (16 × 256) + 上面 256（底は世界の外なので出ない。#294）= 16640
        Assert.Equal(4 * 16 * 256 + 256, quads.Count);
        Assert.Equal(4 * 16 * 256, quads.Count(q => q.Normal.Y == 0f));
    }

    // 3. 最上段 y=255 の石、上は空気 → 上面は y=256 に出る（6 面）。
    [Fact]
    public void MesherEdgeHunt_TopLayer255_AirAbove_TopFaceAtHeight256()
    {
        var reg = new BlockRegistry();
        var stone = reg.Register(new BlockDefinition("t:stone", true, Gray));
        var world = new World(reg);
        var chunk = AddChunk(world, 0, 0);
        chunk.Set(5, 255, 5, stone);

        var quads = SolidQuads(new ChunkMesher().Build(world, new ChunkPos(0, 0), reg));

        Assert.Equal(6, quads.Count);
        var top = Assert.Single(quads, q => q.Normal.Y == 1f);
        Assert.All(top.Verts, v => Assert.Equal(256f, v.Y));
    }

    // 4. 半透明（Translucent）ガラスの隣の不透明な石 → 石の面（ガラス側の面）は出る。
    [Fact]
    public void MesherEdgeHunt_TranslucentNextToOpaque_OpaqueFaceDrawn()
    {
        var reg = new BlockRegistry();
        var stone = reg.Register(new BlockDefinition("t:stone", true, Gray));
        var glass = reg.Register(new BlockDefinition("t:glass", false, Blue, Translucent: true));
        var world = new World(reg);
        var chunk = AddChunk(world, 0, 0);
        chunk.Set(5, 5, 5, glass);
        chunk.Set(6, 5, 5, stone);

        var mesh = new ChunkMesher().Build(world, new ChunkPos(0, 0), reg);

        Assert.Contains(SolidQuads(mesh), q => q.Normal == new Vec3(-1, 0, 0) && AllVerts(q.Verts, v => v.X == 6f));
    }

    // 5. 半透明でない切り抜き（IsOpaque=false）のガラスの隣の石 → 石の面は出る。
    [Fact]
    public void MesherEdgeHunt_CutoutTransparentNextToOpaque_OpaqueFaceDrawn()
    {
        var reg = new BlockRegistry();
        var stone = reg.Register(new BlockDefinition("t:stone", true, Gray));
        var leaf = reg.Register(new BlockDefinition("t:leaf", false, Blue));
        var world = new World(reg);
        var chunk = AddChunk(world, 0, 0);
        chunk.Set(5, 5, 5, leaf);
        chunk.Set(6, 5, 5, stone);

        var mesh = new ChunkMesher().Build(world, new ChunkPos(0, 0), reg);

        Assert.Contains(SolidQuads(mesh), q => q.Normal == new Vec3(-1, 0, 0) && AllVerts(q.Verts, v => v.X == 6f));
    }

    // 6. 透明なブロックの、隣が不透明な面は出ない（石に隠れる）。
    [Fact]
    public void MesherEdgeHunt_TransparentFaceTowardOpaque_Culled()
    {
        var reg = new BlockRegistry();
        var stone = reg.Register(new BlockDefinition("t:stone", true, Gray));
        var glass = reg.Register(new BlockDefinition("t:glass", false, Blue, Translucent: true));
        var world = new World(reg);
        var chunk = AddChunk(world, 0, 0);
        chunk.Set(5, 5, 5, glass);
        chunk.Set(6, 5, 5, stone);

        var mesh = new ChunkMesher().Build(world, new ChunkPos(0, 0), reg);
        var glassQuads = Quads(mesh.TranslucentIndices, mesh.Vertices, mesh.Normals);

        Assert.DoesNotContain(glassQuads, q => q.Normal == new Vec3(1, 0, 0) && AllVerts(q.Verts, v => v.X == 6f));
        // 反対側（空気に面するガラスの -X 面）は出る
        Assert.Contains(glassQuads, q => q.Normal == new Vec3(-1, 0, 0) && AllVerts(q.Verts, v => v.X == 5f));
    }

    // 7. 液体が横に 2 つ並ぶ → 間の面は出ない。外側の横面 6 枚 + 上面 2 枚 = 8 枚。
    [Fact]
    public void MesherEdgeHunt_TwoAdjacentLiquidCells_SharedSideSkipped()
    {
        var reg = new BlockRegistry();
        var water = reg.Register(new BlockDefinition("t:water", false, Blue, Liquid: true));
        var world = new World(reg);
        var chunk = AddChunk(world, 0, 0);
        chunk.Set(5, 5, 5, water);
        chunk.Set(5, 5, 6, water);

        var mesh = new ChunkMesher().Build(world, new ChunkPos(0, 0), reg);
        var quads = WaterQuads(mesh);

        Assert.Equal(8, quads.Count);
        Assert.DoesNotContain(quads, q => Math.Abs(q.Normal.Z) == 1f && AllVerts(q.Verts, v => v.Z == 6f));
        Assert.Equal(2, quads.Count(q => q.Normal.Y == 1f));
    }

    // 8. 液体が縦に 2 つ並ぶ → 下の上面は出ない（上の液体で覆われる）。上面は上の 1 枚だけ。
    [Fact]
    public void MesherEdgeHunt_TwoVerticalLiquidCells_LowerTopSkipped()
    {
        var reg = new BlockRegistry();
        var water = reg.Register(new BlockDefinition("t:water", false, Blue, Liquid: true));
        var world = new World(reg);
        var chunk = AddChunk(world, 0, 0);
        chunk.Set(5, 5, 5, water);
        chunk.Set(5, 6, 5, water);

        var mesh = new ChunkMesher().Build(world, new ChunkPos(0, 0), reg);
        var quads = WaterQuads(mesh);

        // 下 4 枚（上面なし）+ 上 5 枚 = 9
        Assert.Equal(9, quads.Count);
        var tops = quads.Where(q => q.Normal.Y == 1f).ToList();
        Assert.Single(tops);
        Assert.All(tops[0].Verts, v => Assert.Equal(6.875f, v.Y, 3));
    }
}
