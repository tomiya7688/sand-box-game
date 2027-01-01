using SandBox.Core;
using Xunit;

namespace Core.Tests;

public class ChunkMesherWaterTests
{
    private const float Eps = 1e-5f;

    private static (BlockRegistry reg, World world, Chunk chunk, ushort stone, ushort water, ushort glass) Setup()
    {
        var reg = new BlockRegistry();
        var stone = reg.Register(new BlockDefinition("t:stone", true, new Color32(200, 100, 50)));
        var water = reg.Register(new BlockDefinition("t:water", false, new Color32(132, 204, 196), Liquid: true));
        var glass = reg.Register(new BlockDefinition("t:glass", false, new Color32(10, 20, 30)));
        var world = new World(reg);
        var chunk = new Chunk(new ChunkPos(0, 0));
        world.AddChunk(chunk);
        return (reg, world, chunk, stone, water, glass);
    }

    private static MeshData Build(World w, BlockRegistry r) =>
        new ChunkMesher().Build(w, new ChunkPos(0, 0), r);

    private static void Near(float expected, float actual) =>
        Assert.True(MathF.Abs(expected - actual) < Eps, $"expected {expected}, actual {actual}");

    private static void AssertWaterLists(WaterMeshData w)
    {
        Assert.Equal(w.Vertices.Count, w.Normals.Count);
        Assert.Equal(w.Vertices.Count, w.Data.Count);
        Assert.Equal(0, w.Indices.Count % 6);
    }

    /// <summary>水メッシュの頂点のうち、法線が normal に一致するものの位置。</summary>
    private static List<Vec3> WaterVerticesWithNormal(WaterMeshData w, Vec3 normal)
    {
        var list = new List<Vec3>();
        for (int i = 0; i < w.Vertices.Count; i++)
            if (w.Normals[i] == normal) list.Add(w.Vertices[i]);
        return list;
    }

    private static List<WaterVertex> WaterDataWithNormal(WaterMeshData w, Vec3 normal)
    {
        var list = new List<WaterVertex>();
        for (int i = 0; i < w.Vertices.Count; i++)
            if (w.Normals[i] == normal) list.Add(w.Data[i]);
        return list;
    }

    // #62: 上面の頂点 A に、固体に接する辺のビット（WaterEdge）を入れる。同じ上面の 4 頂点は同じ値
    [Fact]
    public void TopFace_BesideSolidWest_CarriesWestBitOnAllFourVertices()
    {
        var (reg, world, chunk, stone, water, _) = Setup();
        chunk.Set(4, 5, 5, stone);
        chunk.Set(5, 5, 5, water);
        var mesh = Build(world, reg);

        var tops = WaterDataWithNormal(mesh.Water, new Vec3(0, 1, 0));
        Assert.Equal(4, tops.Count);
        foreach (var t in tops) Assert.Equal(WaterEdge.West, t.EdgeMask);
    }

    [Fact]
    public void TopFace_BesideSolidEast_CarriesEastBit()
    {
        var (reg, world, chunk, stone, water, _) = Setup();
        chunk.Set(6, 5, 5, stone);
        chunk.Set(5, 5, 5, water);
        var mesh = Build(world, reg);

        foreach (var t in WaterDataWithNormal(mesh.Water, new Vec3(0, 1, 0))) Assert.Equal(WaterEdge.East, t.EdgeMask);
    }

    [Fact]
    public void TopFace_BesideSolidNorthAndSouth_CarriesBothBits()
    {
        // 北は -Z、南は +Z
        var (reg, world, chunk, stone, water, _) = Setup();
        chunk.Set(5, 5, 4, stone);
        chunk.Set(5, 5, 6, stone);
        chunk.Set(5, 5, 5, water);
        var mesh = Build(world, reg);

        foreach (var t in WaterDataWithNormal(mesh.Water, new Vec3(0, 1, 0)))
            Assert.Equal(WaterEdge.North | WaterEdge.South, t.EdgeMask);
    }

    [Fact]
    public void TopFace_InOpenAir_HasNoEdgeBits()
    {
        var (reg, world, chunk, _, water, _) = Setup();
        chunk.Set(5, 5, 5, water);
        var mesh = Build(world, reg);

        foreach (var t in WaterDataWithNormal(mesh.Water, new Vec3(0, 1, 0))) Assert.Equal(0, t.EdgeMask);
    }

    [Fact]
    public void SideFaces_CarryNoEdgeBits_EvenBesideSolid()
    {
        var (reg, world, chunk, stone, water, _) = Setup();
        chunk.Set(4, 5, 5, stone);
        chunk.Set(5, 5, 5, water);
        var mesh = Build(world, reg);

        foreach (var n in new[] { new Vec3(0, 0, -1), new Vec3(1, 0, 0), new Vec3(0, 0, 1) })
            foreach (var s in WaterDataWithNormal(mesh.Water, n)) Assert.Equal(0, s.EdgeMask);
    }

    // #62: 辺までの距離は面の中の座標から出す。世界座標の fract は面の端で 0 に戻り、反対側の辺の線が出る
    [Fact]
    public void TopFace_CarriesLocalCoordsWithinTheCell()
    {
        var (reg, world, chunk, _, water, _) = Setup();
        chunk.Set(5, 5, 7, water);
        var mesh = Build(world, reg);

        var w = mesh.Water;
        int checkedCount = 0;
        for (int i = 0; i < w.Vertices.Count; i++)
        {
            if (w.Normals[i] != new Vec3(0, 1, 0)) continue;
            Near(w.Vertices[i].X - 5, w.Data[i].LocalX);
            Near(w.Vertices[i].Z - 7, w.Data[i].LocalZ);
            checkedCount++;
        }
        Assert.Equal(4, checkedCount);
    }

    [Fact]
    public void SingleWaterBlockInAir_EmitsTopAndFourSides_NoBottom_NoSolid()
    {
        var (reg, world, chunk, _, water, _) = Setup();
        chunk.Set(5, 5, 5, water);
        var mesh = Build(world, reg);

        AssertWaterLists(mesh.Water);
        Assert.Equal(20, mesh.Water.Vertices.Count);
        Assert.Equal(30, mesh.Water.Indices.Count);
        Assert.Empty(WaterVerticesWithNormal(mesh.Water, new Vec3(0, -1, 0)));
        Assert.Equal(4, WaterVerticesWithNormal(mesh.Water, new Vec3(0, 1, 0)).Count);
        foreach (var v in WaterVerticesWithNormal(mesh.Water, new Vec3(0, 1, 0)))
            Near(5 + 0.875f, v.Y);
        Assert.Empty(mesh.Vertices);
        Assert.Empty(mesh.Indices);
    }

    [Fact]
    public void VerticalWater_SeamBetweenBlocksIsNotEmitted_SideTopEdgesFollowTheStack()
    {
        var (reg, world, chunk, _, water, _) = Setup();
        chunk.Set(5, 5, 5, water);
        chunk.Set(5, 6, 5, water);
        var mesh = Build(world, reg);
        var w = mesh.Water;

        AssertWaterLists(w);
        // 下のブロックの上面は出ない。上のブロックの上面だけが出る
        var tops = WaterVerticesWithNormal(w, new Vec3(0, 1, 0));
        Assert.Equal(4, tops.Count);
        foreach (var v in tops) Near(6 + 0.875f, v.Y);
        // 下面は出ない
        Assert.Empty(WaterVerticesWithNormal(w, new Vec3(0, -1, 0)));
        // x=6 の +x 側面: 下のブロックは上端 y+1.0（水が連なる）、上のブロックは下端 6.0 と上端 y+0.875
        var ys = WaterVerticesWithNormal(w, new Vec3(1, 0, 0))
            .Where(v => v.X == 6).Select(v => v.Y).Distinct().OrderBy(y => y).ToArray();
        Assert.Equal(new[] { 5f, 6f, 6 + 0.875f }, ys);
    }

    [Fact]
    public void HorizontalWater_SharedSideIsNotEmitted()
    {
        var (reg, world, chunk, _, water, _) = Setup();
        chunk.Set(5, 5, 5, water);
        chunk.Set(6, 5, 5, water);
        var mesh = Build(world, reg);
        var w = mesh.Water;

        AssertWaterLists(w);
        // 2 ブロックの上面 2 + 外側の側面 6（各ブロック 3 面）= 8 面 = 32 頂点
        Assert.Equal(32, w.Vertices.Count);
        Assert.DoesNotContain(WaterVerticesWithNormal(w, new Vec3(1, 0, 0)), v => v.X == 6);
        Assert.DoesNotContain(WaterVerticesWithNormal(w, new Vec3(-1, 0, 0)), v => v.X == 6);
    }

    [Fact]
    public void WaterBesideDifferentLiquid_SharedSideIsStillEmitted()
    {
        var (reg, world, chunk, _, water, _) = Setup();
        var lava = reg.Register(new BlockDefinition("t:lava", false, new Color32(255, 90, 20), Liquid: true));
        chunk.Set(5, 5, 5, water);
        chunk.Set(6, 5, 5, lava);
        var mesh = Build(world, reg);
        var w = mesh.Water;

        AssertWaterLists(w);
        // 水の +x 側面（隣は別の液体の溶岩）は、同じ液体ではないので出る
        var toLava = WaterVerticesWithNormal(w, new Vec3(1, 0, 0)).Where(v => v.X == 6).ToList();
        Assert.Equal(4, toLava.Count);
    }

    // #200: 深さは水面からの距離（上へ連なる同じ液体の数、最大 8）。水面は 0（浅い）、底に近いほど 1 に近い（深い）
    [Fact]
    public void WaterColumnOnStone_DepthCountsUpFromSurface()
    {
        var (reg, world, chunk, stone, water, _) = Setup();
        for (int x = 3; x <= 7; x++)
            for (int z = 3; z <= 7; z++)
                chunk.Set(x, 4, z, stone);
        // 3 段の水柱（y=5..7）。最上段（水面）は深さ 0、中段は 1/8、底は 2/8
        for (int y = 5; y <= 7; y++) chunk.Set(5, y, 5, water);
        var mesh = Build(world, reg);
        var top = WaterDataWithNormal(mesh.Water, new Vec3(0, 1, 0));
        Assert.Equal(4, top.Count);
        foreach (var v in top) Near(0f, v.Depth01);
        var midSide = WaterDataWithNormal(mesh.Water, new Vec3(1, 0, 0));
        Assert.Contains(midSide, v => MathF.Abs(v.Depth01 - 1 / 8f) < Eps);
        Assert.Contains(midSide, v => MathF.Abs(v.Depth01 - 2 / 8f) < Eps);
        Assert.DoesNotContain(midSide, v => MathF.Abs(v.Depth01 - 3 / 8f) < Eps);
    }

    [Fact]
    public void TallWaterColumn_DepthSaturatesAtOneAtBottom()
    {
        var (reg, world, chunk, stone, water, _) = Setup();
        for (int x = 3; x <= 7; x++)
            for (int z = 3; z <= 7; z++)
                chunk.Set(x, 4, z, stone);
        // 10 段の水柱（y=5..14）。水面（最上段）は 0、底の段は水面から 9 つ上があるので 8 で頭打ち（1.0）
        for (int y = 5; y <= 14; y++) chunk.Set(5, y, 5, water);
        var mesh = Build(world, reg);
        var top = WaterDataWithNormal(mesh.Water, new Vec3(0, 1, 0));
        Assert.Equal(4, top.Count);
        foreach (var v in top) Near(0f, v.Depth01);
        var bottomSide = WaterDataWithNormal(mesh.Water, new Vec3(1, 0, 0))
            .Where(v => v.Depth01 > 0.99f).ToList();
        Assert.NotEmpty(bottomSide);
        foreach (var v in bottomSide) Near(1.0f, v.Depth01);
    }

    [Fact]
    public void StackedWater_SharedSeamVertices_HaveSameAmplitude()
    {
        // #17: 上下に重なる水の境目（同じ位置の頂点）は、同じ波の振幅でないとシェーダーで割れる。
        var (reg, world, chunk, stone, water, _) = Setup();
        chunk.Set(5, 4, 5, water);
        chunk.Set(5, 5, 5, water);
        chunk.Set(4, 5, 4, stone);   // 上の層だけ西側に石（下の層は岸なし）
        chunk.Set(4, 5, 5, stone);
        chunk.Set(4, 5, 6, stone);
        var mesh = Build(world, reg);
        var seam = mesh.Water.Vertices
            .Select((v, i) => (v, d: mesh.Water.Data[i]))
            .Where(t => t.v.Y == 5f && (t.v.X == 5f) && (t.v.Z == 5f || t.v.Z == 6f)).ToList();
        Assert.NotEmpty(seam);
        float first = seam[0].d.Amp01;
        foreach (var t in seam) Near(first, t.d.Amp01);
    }

    [Fact]
    public void WaterOnStone_SideBottomVertices_DoNotMove()
    {
        // #17: 水の底（石の上面と接する下端）は波で持ち上げない。隙間が出るため。
        var (reg, world, chunk, stone, water, _) = Setup();
        chunk.Set(5, 5, 5, water);
        chunk.Set(5, 4, 5, stone);  // 水の下は石（水は積まれていない）
        chunk.Set(4, 5, 5, stone);  // 西側に石の壁（側面を出す）
        var mesh = Build(world, reg);
        var bottoms = mesh.Water.Vertices.Select((v, i) => (v, d: mesh.Water.Data[i], n: mesh.Water.Normals[i]))
            .Where(t => t.n != new Vec3(0, 1, 0) && t.v.Y == 5f).ToList();
        Assert.NotEmpty(bottoms);
        foreach (var t in bottoms) Near(0f, t.d.Amp01);
    }

    [Fact]
    public void ShapedOpaqueWall_CountsAsShore_LikePlainOpaque()
    {
        // 仕様 4.d: 岸は「液体でない不透明ブロック」。形のある不透明ブロック（階段など）も岸に数える。
        var (reg, world, chunk, _, water, _) = Setup();
        var step = new BlockShape("step", false,
            new Box(new Vec3(0, 0, 0), new Vec3(1, 0.5f, 1)), Array.Empty<ShapeArm>());
        var stepId = reg.Register(new BlockDefinition("t:step", true, new Color32(120, 80, 40), null, step));
        chunk.Set(5, 5, 5, water);
        chunk.Set(4, 5, 4, stepId);
        chunk.Set(4, 5, 5, stepId);
        chunk.Set(4, 5, 6, stepId);
        var mesh = Build(world, reg);
        var tops = mesh.Water.Vertices.Select((v, i) => (v, d: mesh.Water.Data[i], n: mesh.Water.Normals[i]))
            .Where(t => t.n == new Vec3(0, 1, 0) && t.v.X == 5).ToList();
        Assert.Equal(2, tops.Count);
        foreach (var t in tops) Near(0.5f, t.d.Shore01);
    }

    [Fact]
    public void StraightShore_VerticesBesideWall_HaveShoreHalf_AndOpenSideHasZero()
    {
        var (reg, world, chunk, stone, water, _) = Setup();
        // 水の西側に石の直線（x=4, z=4..6）。仕様の「直線の岸」は頂点あたり 2/4
        chunk.Set(5, 5, 5, water);
        chunk.Set(4, 5, 4, stone);
        chunk.Set(4, 5, 5, stone);
        chunk.Set(4, 5, 6, stone);
        var mesh = Build(world, reg);
        var tops = mesh.Water.Vertices.Select((v, i) => (v, d: mesh.Water.Data[i], n: mesh.Water.Normals[i]))
            .Where(t => t.n == new Vec3(0, 1, 0)).ToList();
        Assert.Equal(4, tops.Count);
        foreach (var t in tops.Where(t => t.v.X == 5))
        {
            Near(0.5f, t.d.Shore01);
            Near(0.7f, t.d.Amp01);
        }
        foreach (var t in tops.Where(t => t.v.X == 6))
        {
            Near(0f, t.d.Shore01);
            Near(1.0f, t.d.Amp01);
        }
    }

    [Fact]
    public void SurroundedWater_AllTopVerticesHaveShoreThreeQuarters()
    {
        var (reg, world, chunk, stone, water, _) = Setup();
        chunk.Set(5, 5, 5, water);
        // 水の四方と斜めの 8 ブロックを石で囲む（水の中心を除く）
        for (int x = 4; x <= 6; x++)
            for (int z = 4; z <= 6; z++)
                if (!(x == 5 && z == 5)) chunk.Set(x, 5, z, stone);
        var mesh = Build(world, reg);
        var tops = WaterDataWithNormal(mesh.Water, new Vec3(0, 1, 0));
        Assert.Equal(4, tops.Count);
        foreach (var v in tops)
        {
            Near(0.75f, v.Shore01);
            Near(0.55f, v.Amp01);
        }
    }

    [Fact]
    public void StoneAboveWater_WaterTopIsNotEmitted_StoneFaceTowardWaterIsSolid()
    {
        var (reg, world, chunk, stone, water, _) = Setup();
        chunk.Set(5, 5, 5, water);
        chunk.Set(5, 6, 5, stone);
        var withWater = Build(world, reg);
        Assert.Empty(WaterVerticesWithNormal(withWater.Water, new Vec3(0, 1, 0)));
        // 石の水側（下面）は固体として出る
        Assert.Contains(withWater.Vertices.Select((v, i) => (v, n: withWater.Normals[i])),
            t => t.n == new Vec3(0, -1, 0) && t.v.Y == 6);

        // 水を空気にした場合と、石のメッシュの頂点数は同じ（水は固体の面を消さない）
        var (reg2, world2, chunk2, stone2, _, _) = Setup();
        chunk2.Set(5, 6, 5, stone2);
        var airBelow = Build(world2, reg2);
        Assert.Equal(airBelow.Vertices.Count, withWater.Vertices.Count);
        Assert.Equal(airBelow.Indices.Count, withWater.Indices.Count);
    }

    [Fact]
    public void ShapedOpaqueBlockAboveWater_WaterTopIsStillEmitted()
    {
        var (reg, world, chunk, _, water, _) = Setup();
        // 不透明だが Shape を持つブロック（階段など）は面を覆わない
        var stairsShape = new BlockShape("stairs", false,
            new Box(new Vec3(0, 0, 0), new Vec3(1, 0.5f, 1)), Array.Empty<ShapeArm>());
        var stairs = reg.Register(new BlockDefinition("t:stairs", true, new Color32(1, 2, 3), null, stairsShape));
        chunk.Set(5, 5, 5, water);
        chunk.Set(5, 6, 5, stairs);
        var mesh = Build(world, reg);
        var tops = WaterVerticesWithNormal(mesh.Water, new Vec3(0, 1, 0));
        Assert.Equal(4, tops.Count);
        foreach (var v in tops) Near(5 + 0.875f, v.Y);
    }

    [Fact]
    public void WaterAtChunkEdge_UnloadedNeighbourCountsAsAir_SideIsEmitted()
    {
        var (reg, world, chunk, _, water, _) = Setup();
        // チャンク (0,0) の西端 x=0。西隣のチャンクは未読込
        chunk.Set(0, 5, 5, water);
        var mesh = Build(world, reg);
        var west = WaterVerticesWithNormal(mesh.Water, new Vec3(-1, 0, 0));
        Assert.Equal(4, west.Count);
        foreach (var v in west) Assert.Equal(0f, v.X);
    }

    [Fact]
    public void WaterBesideStone_DoesNotChangeAmbientOcclusionOfSolidMesh()
    {
        var (reg, world, chunk, stone, _, _) = Setup();
        for (int x = 3; x <= 7; x++)
            for (int z = 3; z <= 7; z++)
                chunk.Set(x, 5, z, stone);
        var floorOnly = Build(world, reg);

        var (reg2, world2, chunk2, stone2, water2, _) = Setup();
        for (int x = 3; x <= 7; x++)
            for (int z = 3; z <= 7; z++)
                chunk2.Set(x, 5, z, stone2);
        chunk2.Set(5, 6, 5, water2);
        var withWater = Build(world2, reg2);

        // 水は Covers ではないので、石の頂点色（AO）も頂点の並びも変わらない
        Assert.Equal(floorOnly.Colors, withWater.Colors);
        Assert.Equal(floorOnly.Vertices, withWater.Vertices);
        Assert.Equal(floorOnly.Indices, withWater.Indices);
    }

    [Fact]
    public void NonLiquidTranslucentBlock_IsNotEmittedAsWater()
    {
        var (reg, world, chunk, _, _, glass) = Setup();
        chunk.Set(5, 5, 5, glass);
        var mesh = Build(world, reg);
        Assert.Empty(mesh.Water.Vertices);
        Assert.Empty(mesh.Water.Indices);
    }
}
