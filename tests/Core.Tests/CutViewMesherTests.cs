using System.Collections.Generic;
using System.Linq;
using SandBox.Core;
using Xunit;

namespace Core.Tests;

/// <summary>断面ビュー（表示のみ）が、メッシュの面の出方にどう効くか。データは変えない。</summary>
public class CutViewMesherTests
{
    private static (BlockRegistry reg, World world, ushort stone) Setup()
    {
        var reg = new BlockRegistry();
        var stone = reg.Register(new BlockDefinition("t:stone", true, new Color32(1, 2, 3)));
        var world = new World(reg);
        world.AddChunk(new Chunk(new ChunkPos(0, 0)));
        world.AddChunk(new Chunk(new ChunkPos(1, 0)));
        return (reg, world, stone);
    }

    private static MeshData Build(World w, BlockRegistry r, ChunkPos pos, IReadOnlySet<WorldPos> hidden) =>
        new ChunkMesher().Build(w, pos, r, new HashSet<ushort>(), hidden);

    private static IReadOnlySet<WorldPos> Cut(int? level)
    {
        var cut = new CutView();
        if (level is int l) cut.Toggle(l);
        return new CutHiddenCells(cut, new HashSet<WorldPos>());
    }

    [Fact]
    public void Cut_HidesTheBlockAboveTheLevel_AndExposesItsTop()
    {
        var (reg, world, stone) = Setup();
        var chunk = world.GetChunk(new ChunkPos(0, 0))!;
        chunk.Set(5, 5, 5, stone);
        chunk.Set(5, 6, 5, stone);

        // 断面なし: 2 段の石は 10 面（上の石の上面と、下の石の上面は無い）
        Assert.Equal(10 * 4, Build(world, reg, new ChunkPos(0, 0), Cut(null)).Vertices.Count);

        // 段 5 で切る: 上の石は出ない。下の石は 6 面になり、切り口の上面（法線 +Y）が出る
        var cut5 = Build(world, reg, new ChunkPos(0, 0), Cut(5));
        Assert.Equal(6 * 4, cut5.Vertices.Count);
        Assert.Contains(cut5.Normals, n => n == new Vec3(0, 1, 0));
    }

    [Fact]
    public void Cut_AtOrAboveTheTopBlock_ChangesNothing()
    {
        var (reg, world, stone) = Setup();
        var chunk = world.GetChunk(new ChunkPos(0, 0))!;
        chunk.Set(5, 5, 5, stone);
        chunk.Set(5, 6, 5, stone);

        Assert.Equal(10 * 4, Build(world, reg, new ChunkPos(0, 0), Cut(6)).Vertices.Count);
    }

    [Fact]
    public void Cut_AcrossChunkBorder_ExposesTheTopOfTheBlockBelowTheLevelInTheNeighbor()
    {
        var (reg, world, stone) = Setup();
        // チャンク (1,0) の 1 段目（ワールド x = 16）。上の段にある石は、同じ列の上面を隠している
        var neighbor = world.GetChunk(new ChunkPos(1, 0))!;
        neighbor.Set(0, 5, 5, stone);
        neighbor.Set(0, 6, 5, stone);

        // 断面なし: 上の石の上面（高さ Y = 7）だけが出る。下の石の上面は上の石に隠れる
        var uncut = Build(world, reg, new ChunkPos(1, 0), Cut(null));
        Assert.Equal(new[] { 7f }, TopFaceHeights(uncut));

        // 段 5 で切る: 上の石は出ず、下の石の上面（高さ Y = 6）が出る。隣のチャンクの面も同じ規則で切れる
        var cut5 = Build(world, reg, new ChunkPos(1, 0), Cut(5));
        Assert.Equal(new[] { 6f }, TopFaceHeights(cut5));
    }

    /// <summary>上向き（法線 +Y）の面の頂点の高さ（重複を除いて昇順）。</summary>
    private static float[] TopFaceHeights(MeshData mesh) =>
        Enumerable.Range(0, mesh.Vertices.Count)
            .Where(i => mesh.Normals[i] == new Vec3(0, 1, 0))
            .Select(i => mesh.Vertices[i].Y)
            .Distinct()
            .OrderBy(y => y)
            .ToArray();

    [Fact]
    public void Cut_DoesNotChangeTheWorldData()
    {
        var (reg, world, stone) = Setup();
        var chunk = world.GetChunk(new ChunkPos(0, 0))!;
        chunk.Set(5, 6, 5, stone);

        _ = Build(world, reg, new ChunkPos(0, 0), Cut(2));

        Assert.Equal(stone, world.GetBlock(new WorldPos(5, 6, 5)));
    }
}
