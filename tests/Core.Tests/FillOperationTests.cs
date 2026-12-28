using System.Threading;
using SandBox.Core;
using Xunit;

namespace Core.Tests;

public class FillOperationTests
{
    /// <summary>f を別スレッドで走らせ、時間内に戻らなければ失敗にする（無限ループの検出用）。</summary>
    private static FillResult RunWithTimeout(Func<FillResult> f, int milliseconds)
    {
        FillResult? result = null;
        Exception? error = null;
        var thread = new Thread(() =>
        {
            try { result = f(); }
            catch (Exception e) { error = e; }
        }) { IsBackground = true };
        thread.Start();
        if (!thread.Join(milliseconds))
            Assert.Fail($"{milliseconds} ms 以内に戻らなかった（座標が int の上限で折り返し、収集ループが終わらない）");
        if (error is not null) throw error;
        return result!;
    }

    [Fact]
    public void Fill_AtIntMaxValueCoordinate_WithLoadedChunk_ReturnsFinitelyAndRejects()
    {
        // X が int.MaxValue を含むチャンクを読み込んだ状態。範囲の整数上限を越えて x++ が折り返すと、
        // 検証は通ったまま収集ループが終わらない。blockId は 0（空気）なので、正しく拒否されれば変わるセルは 0 のまま。
        var (w, _) = Setup((int.MaxValue >> 4, 0));

        var r = RunWithTimeout(() => FillOperation.Fill(
            w,
            new WorldPos(int.MaxValue - 1, 5, 0),
            new WorldPos(int.MaxValue, 5, 0),
            FillMode.Replace,
            0), 10_000);

        Assert.NotEqual(FillReason.Ok, r.Reason);
        Assert.Equal(0, r.ChangedCount);
    }

    [Fact]
    public void ReplaceBlocks_AtIntMaxValueCoordinate_WithLoadedChunk_ReturnsFinitelyAndRejects()
    {
        // Z 側の同じ境界。置き換え元は石にして、折り返しても収集リストが増え続けないようにする。
        var (w, b) = Setup((0, int.MaxValue >> 4));

        var r = RunWithTimeout(() => FillOperation.ReplaceBlocks(
            w,
            new WorldPos(0, 5, int.MaxValue - 1),
            new WorldPos(0, 5, int.MaxValue),
            b.IdOf("base:stone"),
            0), 10_000);

        Assert.Equal(FillReason.TooLarge, r.Reason);
        Assert.Equal(0, r.ChangedCount);
    }

    [Fact]
    public void Fill_SingleCellWhereNextValueIsIntMaxValue_IsAccepted()
    {
        // コメントの約束: 終端の次の値（MaxX + 1）が int.MaxValue ちょうどなら通す。MaxX = int.MaxValue - 1 の 1 セルは Ok。
        var (w, b) = Setup((int.MaxValue >> 4, 0));
        var stone = b.IdOf("base:stone");
        var p = new WorldPos(int.MaxValue - 1, 5, 0);

        var r = FillOperation.Fill(w, p, p, FillMode.Replace, stone);

        Assert.Equal(FillReason.Ok, r.Reason);
        Assert.Equal(1, r.ChangedCount);
        Assert.Equal(stone, w.GetBlock(p));
    }

    [Fact]
    public void Fill_SingleCellAtIntMaxValue_IsRejectedAsTooLarge()
    {
        // コメントの約束: MaxX + 1 が int.MaxValue を超える（MaxX = int.MaxValue）範囲は TooLarge。1 セルでも同じ。
        var (w, b) = Setup((int.MaxValue >> 4, 0));
        var stone = b.IdOf("base:stone");
        var p = new WorldPos(int.MaxValue, 5, 0);

        var r = FillOperation.Fill(w, p, p, FillMode.Replace, stone);

        Assert.Equal(FillReason.TooLarge, r.Reason);
        Assert.Equal(0, r.ChangedCount);
        Assert.Equal(0, w.GetBlock(p));
    }

    /// <summary>向きの検証用に、座標から決まる向き（East / West / South の循環。North は既定値と区別できないので使わない）。</summary>
    private static Facing FacingAt(int x, int z)
    {
        var k = (x + z) % 3;
        return k == 0 ? Facing.East : k == 1 ? Facing.West : Facing.South;
    }

    [Fact]
    public void Replace_KeepsEachCellsFacing_ForDirectionalBlocks()
    {
        // 向きを持つ階段で箱を埋めたあと、トラップドアで置き換える。置き換えたセルは元の向きのまま残るべき。
        var (w, b) = Setup();
        var stairs = b.IdOf("base:stairs");
        var trapdoor = b.IdOf("base:trapdoor");
        for (var z = 2; z <= 4; z++)
        for (var x = 2; x <= 4; x++)
            w.SetBlock(new WorldPos(x, 5, z), stairs, FacingAt(x, z));

        var r = FillOperation.Fill(w, new WorldPos(2, 5, 2), new WorldPos(4, 5, 4), FillMode.Replace, trapdoor);

        Assert.Equal(FillReason.Ok, r.Reason);
        Assert.Equal(9, r.ChangedCount);
        for (var z = 2; z <= 4; z++)
        for (var x = 2; x <= 4; x++)
        {
            var p = new WorldPos(x, 5, z);
            Assert.Equal(trapdoor, w.GetBlock(p));
            Assert.Equal(FacingAt(x, z), w.GetFacing(p));
        }
    }

    [Fact]
    public void Hollow_KeepsEachCellsFacing_ForDirectionalBlocks()
    {
        // 3x3x3 の箱の外周（面に触れるセル）だけをトラップドアで置き換える。外周のセルは元の向きのまま残るべき。
        var (w, b) = Setup();
        var stairs = b.IdOf("base:stairs");
        var trapdoor = b.IdOf("base:trapdoor");
        for (var y = 5; y <= 7; y++)
        for (var z = 2; z <= 4; z++)
        for (var x = 2; x <= 4; x++)
            w.SetBlock(new WorldPos(x, y, z), stairs, FacingAt(x, z));

        var r = FillOperation.Fill(w, new WorldPos(2, 5, 2), new WorldPos(4, 7, 4), FillMode.Hollow, trapdoor);

        Assert.Equal(FillReason.Ok, r.Reason);
        Assert.Equal(26, r.ChangedCount); // 3x3x3 の外周は 27 - 内側の 1
        for (var y = 5; y <= 7; y++)
        for (var z = 2; z <= 4; z++)
        for (var x = 2; x <= 4; x++)
        {
            var onFace = x == 2 || x == 4 || y == 5 || y == 7 || z == 2 || z == 4;
            var p = new WorldPos(x, y, z);
            if (onFace)
            {
                Assert.Equal(trapdoor, w.GetBlock(p));
                Assert.Equal(FacingAt(x, z), w.GetFacing(p));
            }
            else
            {
                Assert.Equal(stairs, w.GetBlock(p));
            }
        }
    }

    [Fact]
    public void Outline_KeepsEachCellsFacing_ForDirectionalBlocks()
    {
        // 3x3x3 の箱の辺（2 軸以上で端に触れるセル）だけをトラップドアで置き換える。辺のセルは元の向きのまま残るべき。
        var (w, b) = Setup();
        var stairs = b.IdOf("base:stairs");
        var trapdoor = b.IdOf("base:trapdoor");
        for (var y = 5; y <= 7; y++)
        for (var z = 2; z <= 4; z++)
        for (var x = 2; x <= 4; x++)
            w.SetBlock(new WorldPos(x, y, z), stairs, FacingAt(x, z));

        var r = FillOperation.Fill(w, new WorldPos(2, 5, 2), new WorldPos(4, 7, 4), FillMode.Outline, trapdoor);

        Assert.Equal(FillReason.Ok, r.Reason);
        for (var y = 5; y <= 7; y++)
        for (var z = 2; z <= 4; z++)
        for (var x = 2; x <= 4; x++)
        {
            var edges = (x == 2 || x == 4 ? 1 : 0) + (y == 5 || y == 7 ? 1 : 0) + (z == 2 || z == 4 ? 1 : 0);
            var p = new WorldPos(x, y, z);
            if (edges >= 2)
            {
                Assert.Equal(trapdoor, w.GetBlock(p));
                Assert.Equal(FacingAt(x, z), w.GetFacing(p));
            }
            else
            {
                Assert.Equal(stairs, w.GetBlock(p));
            }
        }
    }

    private static (World World, BlockRegistry Blocks) Setup(params (int, int)[] chunks)
    {
        var (blocks, behaviors, _) = StructureTestKit.LoadRealMods();
        var (world, _) = StructureTestKit.NewWorld(blocks, behaviors, chunks.Length == 0 ? new[] { (0, 0) } : chunks);
        return (world, blocks);
    }

    private static int CountBlock(World w, WorldPos min, int sx, int sy, int sz, ushort id)
    {
        var n = 0;
        for (var y = 0; y < sy; y++)
        for (var z = 0; z < sz; z++)
        for (var x = 0; x < sx; x++)
            if (w.GetBlock(new WorldPos(min.X + x, min.Y + y, min.Z + z)) == id) n++;
        return n;
    }

    [Fact]
    public void Replace_FillsWholeBox_CountsOnlyChangedCells()
    {
        var (w, b) = Setup();
        var stone = b.IdOf("base:stone");
        w.SetBlock(new WorldPos(3, 5, 3), stone);

        var r = FillOperation.Fill(w, new WorldPos(2, 5, 2), new WorldPos(4, 6, 4), FillMode.Replace, stone);

        Assert.Equal(FillReason.Ok, r.Reason);
        Assert.Equal(17, r.ChangedCount); // 3×2×3 = 18 cells, 1 was already stone
        Assert.Equal(18, CountBlock(w, new WorldPos(2, 5, 2), 3, 2, 3, stone));
    }

    [Fact]
    public void Fill_AcceptsCornersInAnyOrder()
    {
        var (w1, b1) = Setup();
        var (w2, _) = Setup();
        var id = b1.IdOf("base:stone");
        var r1 = FillOperation.Fill(w1, new WorldPos(2, 5, 2), new WorldPos(6, 7, 5), FillMode.Hollow, id);
        var r2 = FillOperation.Fill(w2, new WorldPos(6, 7, 5), new WorldPos(2, 5, 2), FillMode.Hollow, id);
        Assert.Equal(r1.ChangedCount, r2.ChangedCount);
        Assert.Equal(CountBlock(w1, new WorldPos(2, 5, 2), 5, 3, 4, id), CountBlock(w2, new WorldPos(2, 5, 2), 5, 3, 4, id));
    }

    [Fact]
    public void Hollow_LeavesInteriorAlone()
    {
        var (w, b) = Setup();
        var stone = b.IdOf("base:stone");

        var r = FillOperation.Fill(w, new WorldPos(2, 5, 2), new WorldPos(4, 7, 4), FillMode.Hollow, stone);

        Assert.Equal(FillReason.Ok, r.Reason);
        Assert.Equal(26, r.ChangedCount); // 3×3×3 − 1 inner cell
        Assert.Equal(0, w.GetBlock(new WorldPos(3, 6, 3)));
        Assert.Equal(stone, w.GetBlock(new WorldPos(2, 6, 3)));
    }

    [Fact]
    public void Hollow_OnOneCellThickBox_FillsEverything()
    {
        var (w, b) = Setup();
        var r = FillOperation.Fill(w, new WorldPos(2, 5, 2), new WorldPos(2, 5, 6), FillMode.Hollow, b.IdOf("base:stone"));
        Assert.Equal(5, r.ChangedCount);
    }

    [Fact]
    public void Outline_2x2x2_IsAllEightCells()
    {
        var (w, b) = Setup();
        var r = FillOperation.Fill(w, new WorldPos(2, 5, 2), new WorldPos(3, 6, 3), FillMode.Outline, b.IdOf("base:stone"));
        Assert.Equal(FillReason.Ok, r.Reason);
        Assert.Equal(8, r.ChangedCount);
    }

    [Fact]
    public void Outline_3x3x3_LeavesFaceCentersAndInteriorAir()
    {
        var (w, b) = Setup();
        var stone = b.IdOf("base:stone");
        var r = FillOperation.Fill(w, new WorldPos(2, 5, 2), new WorldPos(4, 7, 4), FillMode.Outline, stone);

        Assert.Equal(20, r.ChangedCount); // 8 corners + 12 edge middles
        Assert.Equal(0, w.GetBlock(new WorldPos(3, 6, 3))); // center
        Assert.Equal(0, w.GetBlock(new WorldPos(3, 5, 3))); // bottom face center (on the face, not an edge)
        Assert.Equal(stone, w.GetBlock(new WorldPos(3, 5, 2))); // edge middle
    }

    [Fact]
    public void Outline_ThinLine_IsEveryCell()
    {
        var (w, b) = Setup();
        var r = FillOperation.Fill(w, new WorldPos(2, 5, 2), new WorldPos(2, 5, 6), FillMode.Outline, b.IdOf("base:stone"));
        Assert.Equal(FillReason.Ok, r.Reason);
        Assert.Equal(5, r.ChangedCount); // 1×1×5 line: every cell is on the outline
    }

    [Fact]
    public void Outline_FlatSlab_IsItsPerimeter()
    {
        var (w, b) = Setup();
        var r = FillOperation.Fill(w, new WorldPos(2, 5, 2), new WorldPos(6, 5, 6), FillMode.Outline, b.IdOf("base:stone"));
        Assert.Equal(FillReason.Ok, r.Reason);
        Assert.Equal(16, r.ChangedCount); // 5×5 square: 5×5 − 3×3 inner
        Assert.Equal(0, w.GetBlock(new WorldPos(4, 5, 4)));
    }

    [Fact]
    public void Replace_SingleCell_ChangesOne()
    {
        var (w, b) = Setup();
        var r = FillOperation.Fill(w, new WorldPos(3, 5, 3), new WorldPos(3, 5, 3), FillMode.Replace, b.IdOf("base:stone"));
        Assert.Equal(1, r.ChangedCount);
    }

    [Fact]
    public void Replace_SameBlockAlreadyThere_ChangesNothing()
    {
        var (w, b) = Setup();
        var stone = b.IdOf("base:stone");
        FillOperation.Fill(w, new WorldPos(2, 5, 2), new WorldPos(3, 5, 3), FillMode.Replace, stone);
        var r = FillOperation.Fill(w, new WorldPos(2, 5, 2), new WorldPos(3, 5, 3), FillMode.Replace, stone);
        Assert.Equal(FillReason.Ok, r.Reason);
        Assert.Equal(0, r.ChangedCount);
    }

    [Fact]
    public void Replace_AtVolumeLimit_IsAccepted()
    {
        var (w, b) = Setup((0, 0), (1, 0), (0, 1), (1, 1));
        var r = FillOperation.Fill(w, new WorldPos(0, 5, 0), new WorldPos(31, 36, 31), FillMode.Replace, b.IdOf("base:stone"));
        Assert.Equal(FillReason.Ok, r.Reason);
        Assert.Equal(FillLimits.MaxVolume, r.ChangedCount); // 32×32×32 = 32768
    }

    [Fact]
    public void Replace_OverVolumeLimit_IsRejectedAndChangesNothing()
    {
        var (w, b) = Setup((0, 0), (1, 0), (0, 1), (1, 1), (2, 0), (2, 1));
        var stone = b.IdOf("base:stone");
        // 33×32×32 = 33792 > 32768
        var r = FillOperation.Fill(w, new WorldPos(0, 5, 0), new WorldPos(32, 36, 31), FillMode.Replace, stone);
        Assert.Equal(FillReason.TooLarge, r.Reason);
        Assert.Equal(0, r.ChangedCount);
        Assert.Equal(0, CountBlock(w, new WorldPos(0, 5, 0), 32, 32, 32, stone));
    }

    [Fact]
    public void Replace_OverVolumeLimit_RejectionLeavesOuterColumnUnchanged()
    {
        var (w, b) = Setup((0, 0), (1, 0), (0, 1), (1, 1), (2, 0), (2, 1));
        var stone = b.IdOf("base:stone");
        // x=32 の列は 33×32×32 の範囲の一番外側（32×32×32 の集計の外）
        var before = new ushort[32 * 32];
        for (var y = 0; y < 32; y++)
        for (var z = 0; z < 32; z++)
            before[y * 32 + z] = w.GetBlock(new WorldPos(32, 5 + y, z));

        var r = FillOperation.Fill(w, new WorldPos(0, 5, 0), new WorldPos(32, 36, 31), FillMode.Replace, stone);
        Assert.Equal(FillReason.TooLarge, r.Reason);
        Assert.Equal(0, r.ChangedCount);

        for (var y = 0; y < 32; y++)
        for (var z = 0; z < 32; z++)
            Assert.Equal(before[y * 32 + z], w.GetBlock(new WorldPos(32, 5 + y, z)));
    }

    [Fact]
    public void Fill_OutsideHeight_IsRejected()
    {
        var (w, b) = Setup();
        var r = FillOperation.Fill(w, new WorldPos(2, -1, 2), new WorldPos(3, 2, 3), FillMode.Replace, b.IdOf("base:stone"));
        Assert.Equal(FillReason.OutOfHeight, r.Reason);
        Assert.Equal(0, r.ChangedCount);
    }

    [Fact]
    public void Fill_UnloadedChunk_IsRejectedAndChangesNothing()
    {
        var (w, b) = Setup();
        var stone = b.IdOf("base:stone");
        var r = FillOperation.Fill(w, new WorldPos(14, 5, 2), new WorldPos(18, 5, 3), FillMode.Replace, stone);
        Assert.Equal(FillReason.ChunkNotLoaded, r.Reason);
        Assert.Equal(0, r.ChangedCount);
        Assert.Equal(0, w.GetBlock(new WorldPos(14, 5, 2)));
    }

    [Fact]
    public void Fill_UnknownBlockId_IsRejectedAndChangesNothing()
    {
        var (w, b) = Setup();
        var r = FillOperation.Fill(w, new WorldPos(2, 5, 2), new WorldPos(3, 5, 3), FillMode.Replace, (ushort)b.Count);
        Assert.Equal(FillReason.UnknownBlock, r.Reason);
        Assert.Equal(0, r.ChangedCount);
        Assert.Equal(0, w.GetBlock(new WorldPos(2, 5, 2)));
    }
}
