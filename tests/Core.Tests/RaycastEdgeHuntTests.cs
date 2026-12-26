using SandBox.Core;
using Xunit;

namespace Core.Tests;

// 視線判定（VoxelRaycast.Cast）の境界を探すテスト。
// 各テストの先頭コメントに PASS-confirmed（仕様どおり）か FAIL-finding（誤った結果＝発見）を書く。
// FAIL-finding のテストは意図的に失敗させたままにする（修正はしない）。
public class RaycastEdgeHuntTests
{
    private static World Build(params WorldPos[] solids)
    {
        var reg = new BlockRegistry();
        var stone = reg.Register(new BlockDefinition("base:stone", true, default));
        var world = new World(reg);
        var chunks = new Dictionary<ChunkPos, Chunk>();
        foreach (var p in solids)
        {
            var cp = p.Chunk;
            if (!chunks.TryGetValue(cp, out var c)) { c = new Chunk(cp); chunks[cp] = c; }
            c.Set(p.LocalX, p.Y, p.LocalZ, stone);
        }
        foreach (var c in chunks.Values) world.AddChunk(c);
        return world;
    }

    private static RayHit? Cast(World world, Vec3 origin, Vec3 dir, float maxDistance)
        => VoxelRaycast.Cast(world, origin, dir, maxDistance, id => id != 0);

    // PASS-confirmed: ゼロベクトルの方向は仕様どおり当たりなし（null）。
    [Fact]
    public void RaycastEdgeHunt_ZeroDirection_ReturnsNull()
    {
        var world = Build(new WorldPos(5, 5, 5));
        Assert.Null(Cast(world, new Vec3(0.5f, 5.5f, 5.5f), new Vec3(0, 0, 0), 20));
    }

    // FAIL-finding: 方向 (1e-25,0,0) は非ゼロだが、長さの二乗が float で 0 に丸まり len==0 として null を返す。
    // 期待: 非ゼロの方向なので x 方向のブロック (5,5,5) に当たる。
    [Fact]
    public void RaycastEdgeHunt_VeryTinyDirection_HitsBlockAlongIt()
    {
        var world = Build(new WorldPos(5, 5, 5));
        var hit = Cast(world, new Vec3(0.5f, 5.5f, 5.5f), new Vec3(1e-25f, 0, 0), 20);
        Assert.NotNull(hit);
        Assert.Equal(new WorldPos(5, 5, 5), hit!.Value.Block);
    }

    // PASS-confirmed: 1e-20 は二乗が denormal 範囲で残るため正規化でき、(5,5,5) に当たる。
    [Fact]
    public void RaycastEdgeHunt_SmallDirection_1e20_HitsBlock()
    {
        var world = Build(new WorldPos(5, 5, 5));
        var hit = Cast(world, new Vec3(0.5f, 5.5f, 5.5f), new Vec3(1e-20f, 0, 0), 20);
        Assert.NotNull(hit);
        Assert.Equal(new WorldPos(5, 5, 5), hit!.Value.Block);
    }

    // PASS-confirmed: 1e19 は長さの二乗 1e38 が float の範囲内に収まり、正規化して当たる。
    [Fact]
    public void RaycastEdgeHunt_LargeDirection_1e19_HitsBlock()
    {
        var world = Build(new WorldPos(5, 5, 5));
        var hit = Cast(world, new Vec3(0.5f, 5.5f, 5.5f), new Vec3(1e19f, 0, 0), 20);
        Assert.NotNull(hit);
        Assert.Equal(new WorldPos(5, 5, 5), hit!.Value.Block);
    }

    // FAIL-finding: 方向 (1e20,0,0) は有限だが、長さの二乗が float で無限大になり len==inf として null を返す。
    // 期待: 向きは (1,0,0) と同じなので (5,5,5) に当たる。
    [Fact]
    public void RaycastEdgeHunt_HugeDirection_1e20_HitsBlock()
    {
        var world = Build(new WorldPos(5, 5, 5));
        var hit = Cast(world, new Vec3(0.5f, 5.5f, 5.5f), new Vec3(1e20f, 0, 0), 20);
        Assert.NotNull(hit);
        Assert.Equal(new WorldPos(5, 5, 5), hit!.Value.Block);
    }

    // PASS-confirmed: 無限大の成分を持つ方向は #152 の仕様どおり当たりなし（null）。
    [Fact]
    public void RaycastEdgeHunt_InfiniteComponentDirection_ReturnsNull()
    {
        var world = Build(new WorldPos(0, 10, 0));
        Assert.Null(Cast(world, new Vec3(0.5f, 0.5f, 0.5f), new Vec3(0, float.PositiveInfinity, 0), 20));
    }

    // PASS-confirmed: NaN を含む方向は仕様どおり当たりなし（null）。
    [Fact]
    public void RaycastEdgeHunt_NaNDirection_ReturnsNull()
    {
        var world = Build(new WorldPos(5, 5, 5));
        Assert.Null(Cast(world, new Vec3(0.5f, 5.5f, 5.5f), new Vec3(float.NaN, 0, 0), 20));
        Assert.Null(Cast(world, new Vec3(0.5f, 5.5f, 5.5f), new Vec3(1, float.NaN, 0), 20));
    }

    // PASS-confirmed: 始点が整数座標（セル境界上）で +x に進むとき、始点のセル (5) の先にある (6,5,5) に当たり、設置先は (5,5,5)。
    [Fact]
    public void RaycastEdgeHunt_OriginOnCellBoundary_PositiveX_HitsNextCell()
    {
        var world = Build(new WorldPos(6, 5, 5));
        var hit = Cast(world, new Vec3(5.0f, 5.5f, 5.5f), new Vec3(1, 0, 0), 20);
        Assert.NotNull(hit);
        Assert.Equal(new WorldPos(6, 5, 5), hit!.Value.Block);
        Assert.Equal(new WorldPos(5, 5, 5), hit.Value.Adjacent);
    }

    // PASS-confirmed: 始点 x=5.0（境界）から −x に進むと、始点のセル 5 ではなく直後の (4,5,5) に当たる。
    [Fact]
    public void RaycastEdgeHunt_OriginOnCellBoundary_NegativeX_HitsCellBehind()
    {
        var world = Build(new WorldPos(4, 5, 5));
        var hit = Cast(world, new Vec3(5.0f, 5.5f, 5.5f), new Vec3(-1, 0, 0), 20);
        Assert.NotNull(hit);
        Assert.Equal(new WorldPos(4, 5, 5), hit!.Value.Block);
        Assert.Equal(new WorldPos(5, 5, 5), hit.Value.Adjacent);
    }

    // PASS-confirmed: 始点が境界上（x=5.0）で +x に進むとき、後ろ側（セル 4）のブロックには当たらない。
    [Fact]
    public void RaycastEdgeHunt_OriginOnCellBoundary_DoesNotHitBlockBehind()
    {
        var world = Build(new WorldPos(4, 5, 5));
        Assert.Null(Cast(world, new Vec3(5.0f, 5.5f, 5.5f), new Vec3(1, 0, 0), 20));
    }

    // PASS-confirmed: 始点 x=4.0（境界）から +x に進むと、(5,5,5) に当たり、設置先は (4,5,5)。
    [Fact]
    public void RaycastEdgeHunt_OriginOnCellBoundary_LowerEdge_HitsAdjacentCell()
    {
        var world = Build(new WorldPos(5, 5, 5));
        var hit = Cast(world, new Vec3(4.0f, 5.5f, 5.5f), new Vec3(1, 0, 0), 20);
        Assert.NotNull(hit);
        Assert.Equal(new WorldPos(5, 5, 5), hit!.Value.Block);
        Assert.Equal(new WorldPos(4, 5, 5), hit.Value.Adjacent);
    }

    // PASS-confirmed: 始点がブロックの面ちょうど（x=6.0）で、そこから 1.0 先の面に当たる。maxDistance=1.0 は含まれる。
    [Fact]
    public void RaycastEdgeHunt_OriginOnFace_ExactDistanceToNextFace_Hits()
    {
        var world = Build(new WorldPos(6, 5, 5));
        var hit = Cast(world, new Vec3(5.0f, 5.5f, 5.5f), new Vec3(1, 0, 0), 1.0f);
        Assert.NotNull(hit);
        Assert.Equal(new WorldPos(6, 5, 5), hit!.Value.Block);
    }

    // PASS-confirmed: 面までの距離ちょうど（4.5）で止めると当たる。わずかに短い（4.4999）と当たらない。
    [Fact]
    public void RaycastEdgeHunt_MaxDistanceExactlyAtBlockFace_Hits_JustShortMisses()
    {
        var world = Build(new WorldPos(5, 5, 5));
        var origin = new Vec3(0.5f, 5.5f, 5.5f);
        Assert.NotNull(Cast(world, origin, new Vec3(1, 0, 0), 4.5f));
        Assert.Null(Cast(world, origin, new Vec3(1, 0, 0), 4.4999f));
    }

    // PASS-confirmed: 任意の小数位置の始点から、整数の面までの距離を float で渡すと、その面に当たる（±0 の誤差で外さない）。
    [Fact]
    public void RaycastEdgeHunt_AxisAlignedFaceSweep_ExactDistanceHits()
    {
        var world = Build(new WorldPos(3, 5, 5));
        foreach (var fx in new[] { 0.0f, 0.1f, 0.25f, 0.5f, 0.9f, 0.999f })
        {
            var origin = new Vec3(fx, 5.5f, 5.5f);
            float exact = 3f - fx;
            var hit = Cast(world, origin, new Vec3(1, 0, 0), exact);
            Assert.True(hit is not null, $"fx={fx} で面までの距離ちょうど {exact} なのに当たらなかった");
            Assert.Equal(new WorldPos(3, 5, 5), hit!.Value.Block);
        }
    }

    // PASS-confirmed: 斜め方向 (2,1,0) で x=1 の面に入る距離 d を、±1e-5 の相対誤差で挟むと、
    // 手前では当たらず、奥では当たる。面ちょうどの距離はこの許容内で扱う（浮動小数点の丸め差を問題にしない）。
    [Fact]
    public void RaycastEdgeHunt_DiagonalRay_FaceDistanceWithinTolerance()
    {
        var world = Build(new WorldPos(1, 0, 0));
        var origin = new Vec3(0.5f, 0.5f, 0.5f);
        var dir = new Vec3(2, 1, 0);
        double d = 0.5 * Math.Sqrt(5) / 2; // x=1 の面に入る距離（正規化した方向）
        var justBeyond = Cast(world, origin, dir, (float)(d * (1 + 1e-5)));
        Assert.NotNull(justBeyond);
        Assert.Equal(new WorldPos(1, 0, 0), justBeyond!.Value.Block);
        Assert.Null(Cast(world, origin, dir, (float)(d * (1 - 1e-5))));
    }

    // PASS-confirmed: 負の最大距離で、始点が空気中なら当たりなし（null）。
    [Fact]
    public void RaycastEdgeHunt_NegativeMaxDistance_FromAir_ReturnsNull()
    {
        var world = Build(new WorldPos(5, 5, 5));
        Assert.Null(Cast(world, new Vec3(0.5f, 5.5f, 5.5f), new Vec3(1, 0, 0), -1f));
    }

    // FAIL-finding: 始点が固体の内部なら R6 どおり、距離によらずそのブロックを返すべきだが、
    // maxDistance<=0 の判定が固体判定より先にあるため、maxDistance=0 で null を返す。
    [Fact]
    public void RaycastEdgeHunt_ZeroMaxDistance_OriginInsideSolid_ReportsThatBlock()
    {
        var world = Build(new WorldPos(5, 5, 5));
        var hit = Cast(world, new Vec3(5.5f, 5.5f, 5.5f), new Vec3(1, 0, 0), 0f);
        Assert.NotNull(hit);
        Assert.Equal(new WorldPos(5, 5, 5), hit!.Value.Block);
        Assert.Equal(hit.Value.Block, hit.Value.Adjacent);
    }

    // FAIL-finding: 上と同じ理由。負の最大距離でも、始点が固体内なら R6 どおりそのブロックを返すべきだが null になる。
    [Fact]
    public void RaycastEdgeHunt_NegativeMaxDistance_OriginInsideSolid_ReportsThatBlock()
    {
        var world = Build(new WorldPos(5, 5, 5));
        var hit = Cast(world, new Vec3(5.5f, 5.5f, 5.5f), new Vec3(1, 0, 0), -1f);
        Assert.NotNull(hit);
        Assert.Equal(new WorldPos(5, 5, 5), hit!.Value.Block);
        Assert.Equal(hit.Value.Block, hit.Value.Adjacent);
    }

    // PASS-confirmed: 負のブロック座標（チャンク -1 側）を跨ぐ −x 方向のレイが、(-1,5,5) に当たり設置先は (0,5,5)。
    [Fact]
    public void RaycastEdgeHunt_RayAcrossNegativeChunkBoundary_HitsCorrectBlock()
    {
        var world = Build(new WorldPos(-1, 5, 5));
        var hit = Cast(world, new Vec3(0.5f, 5.5f, 5.5f), new Vec3(-1, 0, 0), 20);
        Assert.NotNull(hit);
        Assert.Equal(new WorldPos(-1, 5, 5), hit!.Value.Block);
        Assert.Equal(new WorldPos(0, 5, 5), hit.Value.Adjacent);
    }

    // PASS-confirmed: 負の側ぎりぎり（x=-1e-6）の始点は floor で -1 のセルに入り、そのセルが固体なら内部判定になる。
    [Fact]
    public void RaycastEdgeHunt_OriginJustBelowZero_FloorsToNegativeCell()
    {
        var world = Build(new WorldPos(-1, 5, 5));
        var hit = Cast(world, new Vec3(-1e-6f, 5.5f, 5.5f), new Vec3(1, 0, 0), 20);
        Assert.NotNull(hit);
        Assert.Equal(new WorldPos(-1, 5, 5), hit!.Value.Block);
        Assert.Equal(hit.Value.Block, hit.Value.Adjacent);
    }

    // PASS-confirmed: ワールド上端（y=255）のブロックへ、高さ 300 の空中から下向きに撃つと (0,255,0) に当たり設置先は (0,256,0)。
    [Fact]
    public void RaycastEdgeHunt_DownwardFromAboveWorldTop_HitsTopBlock()
    {
        var world = Build(new WorldPos(0, 255, 0));
        var hit = Cast(world, new Vec3(0.5f, 300.5f, 0.5f), new Vec3(0, -1, 0), 100);
        Assert.NotNull(hit);
        Assert.Equal(new WorldPos(0, 255, 0), hit!.Value.Block);
        Assert.Equal(new WorldPos(0, 256, 0), hit.Value.Adjacent);
    }

    // PASS-confirmed: ワールド底（y=0）より下（y=-5.5）から上向きに撃つと (0,0,0) に当たり、設置先は (0,-1,0)。
    [Fact]
    public void RaycastEdgeHunt_UpwardFromBelowWorldBottom_HitsBottomBlock()
    {
        var world = Build(new WorldPos(0, 0, 0));
        var hit = Cast(world, new Vec3(0.5f, -5.5f, 0.5f), new Vec3(0, 1, 0), 100);
        Assert.NotNull(hit);
        Assert.Equal(new WorldPos(0, 0, 0), hit!.Value.Block);
        Assert.Equal(new WorldPos(0, -1, 0), hit.Value.Adjacent);
    }

    // PASS-confirmed: 固体がないワールドの上下端を通る有限距離のレイは、当たりなし（null）で終わる。
    [Fact]
    public void RaycastEdgeHunt_NothingSolid_ThroughWorldTopAndBottom_ReturnsNull()
    {
        var world = Build(new WorldPos(0, 0, 0));
        Assert.Null(Cast(world, new Vec3(0.5f, 300.5f, 0.5f), new Vec3(0, 1, 0), 1000));
        Assert.Null(Cast(world, new Vec3(0.5f, -300.5f, 0.5f), new Vec3(0, -1, 0), 1000));
    }

    // FAIL-finding: 座標 16777215.9 は float で 16777216.0 に丸まり、始点のセルが 16777216 になる。
    // 本来は固体セル (16777215,5,5) の内部からの撃ち出しなので内部判定（Adjacent==Block）になるべきだが、
    // 一つ先のセルから入ったとして隣接面（Adjacent != Block）を返す。
    [Fact]
    public void RaycastEdgeHunt_FarOriginFloatRounding_StartsInWrongCell()
    {
        var world = Build(new WorldPos(16777215, 5, 5));
        var hit = Cast(world, new Vec3(16777215.9f, 5.5f, 5.5f), new Vec3(-1, 0, 0), 20);
        Assert.NotNull(hit);
        Assert.Equal(new WorldPos(16777215, 5, 5), hit!.Value.Block);
        Assert.Equal(hit.Value.Block, hit.Value.Adjacent);
    }

    // FAIL-finding: int の範囲外（3e9）の始点を (int) でキャストすると、x64 では int.MinValue に化けて、
    // そこに置かれた固体（幻の位置）に当たる。範囲外の始点は当たりなし（null）であるべき。
    [Fact]
    public void RaycastEdgeHunt_OriginBeyondIntRange_DoesNotHitPhantomCell()
    {
        var world = Build(new WorldPos(int.MinValue, 5, 5));
        Assert.Null(Cast(world, new Vec3(3.0e9f, 5.5f, 5.5f), new Vec3(1, 0, 0), 20));
    }

    // FAIL-finding: int.MaxValue の手前から +x に進むと、DDA の x が int の端でラップして int.MinValue のセルに入り、
    // そこに置かれた固体（幻）に当たる。ワールドの外へ出たら当たりなし（null）であるべき。
    [Fact]
    public void RaycastEdgeHunt_StepPastIntMaxValue_WrapsIntoPhantomCell()
    {
        var world = Build(new WorldPos(int.MinValue, 5, 5));
        Assert.Null(Cast(world, new Vec3(2147483520.0f, 5.5f, 5.5f), new Vec3(1, 0, 0), 1000));
    }
}
