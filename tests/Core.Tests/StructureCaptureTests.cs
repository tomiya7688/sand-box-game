using System.Threading;
using SandBox.Core;
using Xunit;

namespace Core.Tests;

public class StructureCaptureTests
{
    /// <summary>f を別スレッドで走らせ、時間内に戻らなければ失敗にする（無限ループの検出用）。</summary>
    private static CaptureResult RunWithTimeout(Func<CaptureResult> f, int milliseconds)
    {
        CaptureResult? result = null;
        Exception? error = null;
        var thread = new Thread(() =>
        {
            try { result = f(); }
            catch (Exception e) { error = e; }
        }) { IsBackground = true };
        thread.Start();
        if (!thread.Join(milliseconds))
            Assert.Fail($"{milliseconds} ms 以内に戻らなかった（座標が int の上限で折り返し、取り込みのループが終わらない）");
        if (error is not null) throw error;
        return result!;
    }

    [Fact]
    public void Capture_AtIntMaxValueCoordinate_WithLoadedChunk_ReturnsFinitelyAndRejects()
    {
        // X が int.MaxValue を含むチャンクを読み込んだ状態。範囲の整数上限を越えて x++ が折り返すと、
        // 検証は通ったまま走査が終わらない。箱は空気だけなので、正しく拒否されればテンプレートは作られない。
        var (w, _) = Setup((int.MaxValue >> 4, 0));

        var r = RunWithTimeout(() => StructureCapture.Capture(
            w,
            new WorldPos(int.MaxValue - 1, 5, 0),
            new WorldPos(int.MaxValue, 5, 0),
            "x"), 10_000);

        Assert.NotEqual(CaptureReason.Ok, r.Reason);
        Assert.Null(r.Template);
    }

    private static (World World, BlockRegistry Blocks) Setup(params (int, int)[] chunks)
    {
        var (blocks, behaviors, _) = StructureTestKit.LoadRealMods();
        var (world, _) = StructureTestKit.NewWorld(blocks, behaviors, chunks.Length == 0 ? new[] { (0, 0) } : chunks);
        return (world, blocks);
    }

    private static void Fill(World w, BlockRegistry b, WorldPos min, int sx, int sy, int sz, string name = "base:stone")
    {
        var id = b.IdOf(name);
        for (var y = 0; y < sy; y++)
        for (var z = 0; z < sz; z++)
        for (var x = 0; x < sx; x++)
            w.SetBlock(new WorldPos(min.X + x, min.Y + y, min.Z + z), id);
    }

    [Fact]
    public void Capture_ReadsBoxBetweenTwoCorners_AnyOrder()
    {
        var (w, b) = Setup();
        Fill(w, b, new WorldPos(2, 5, 2), 3, 2, 3);
        var a = new WorldPos(2, 5, 2);
        var c = new WorldPos(4, 6, 4);
        var r1 = StructureCapture.Capture(w, a, c, "x");
        var r2 = StructureCapture.Capture(w, c, a, "x");
        Assert.Equal(CaptureReason.Ok, r1.Reason);
        Assert.Equal(r1.Template!.Size, r2.Template!.Size);
        Assert.Equal(new StructureSize(3, 2, 3), r1.Template.Size);
        Assert.Equal(r1.Template.Cells, r2.Template!.Cells);
        Assert.Equal(18, r1.Template.Cells.Count);
    }

    [Fact]
    public void Capture_SkipsAirAndUsesMinCornerAsOrigin()
    {
        var (w, b) = Setup();
        w.SetBlock(new WorldPos(3, 5, 3), b.IdOf("base:stone"));
        w.SetBlock(new WorldPos(5, 6, 5), b.IdOf("base:stone"));
        var r = StructureCapture.Capture(w, new WorldPos(5, 6, 5), new WorldPos(3, 5, 3), null);
        var cells = r.Template!.Cells;
        Assert.Equal(2, cells.Count);
        Assert.Equal(new StructureCell(0, 0, 0, "base:stone", null), cells[0]);
        Assert.Equal(new StructureCell(2, 1, 2, "base:stone", null), cells[1]);
    }

    [Fact]
    public void Capture_StoresFacingOnlyForFacingShapes()
    {
        var (w, b) = Setup();
        w.SetBlock(new WorldPos(3, 5, 3), b.IdOf("base:stairs"), Facing.West);
        w.SetBlock(new WorldPos(4, 5, 3), b.IdOf("base:stone"));
        var cells = StructureCapture.Capture(w, new WorldPos(3, 5, 3), new WorldPos(4, 5, 3), null).Template!.Cells;
        Assert.Equal(Facing.West, cells.Single(c => c.Block == "base:stairs").Facing);
        Assert.Null(cells.Single(c => c.Block == "base:stone").Facing);
    }

    [Fact]
    public void Capture_EmptyBox_Refused()
    {
        var (w, _) = Setup();
        var r = StructureCapture.Capture(w, new WorldPos(1, 5, 1), new WorldPos(3, 6, 3), null);
        Assert.Equal(CaptureReason.Empty, r.Reason);
        Assert.Null(r.Template);
    }

    [Theory]
    [InlineData(33, 1, 1)]
    [InlineData(1, 17, 1)]
    [InlineData(1, 1, 33)]
    public void Capture_TooLarge_Refused(int sx, int sy, int sz)
    {
        var (w, _) = Setup((0, 0), (1, 0), (2, 0), (0, 1), (1, 1), (2, 1), (0, 2), (1, 2), (2, 2));
        var r = StructureCapture.Capture(w, new WorldPos(0, 5, 0), new WorldPos(sx - 1, 5 + sy - 1, sz - 1), null);
        Assert.Equal(CaptureReason.TooLarge, r.Reason);
        Assert.Null(r.Template);
    }

    [Fact]
    public void Capture_MoreThan4096Cells_Refused()
    {
        var (w, b) = Setup((0, 0), (1, 0), (0, 1), (1, 1));
        Fill(w, b, new WorldPos(0, 5, 0), 17, 16, 16);
        var r = StructureCapture.Capture(w, new WorldPos(0, 5, 0), new WorldPos(16, 20, 15), null);
        Assert.Equal(CaptureReason.TooLarge, r.Reason);
        Assert.Null(r.Template);
    }

    [Fact]
    public void Capture_UnloadedChunk_Refused()
    {
        var (w, b) = Setup((0, 0));
        w.SetBlock(new WorldPos(14, 5, 4), b.IdOf("base:stone"));
        var r = StructureCapture.Capture(w, new WorldPos(14, 5, 4), new WorldPos(17, 5, 4), null);
        Assert.Equal(CaptureReason.ChunkNotLoaded, r.Reason);
        Assert.Null(r.Template);
    }

    [Fact]
    public void Capture_OutOfHeight_Refused()
    {
        var (w, _) = Setup();
        var r = StructureCapture.Capture(w, new WorldPos(1, -1, 1), new WorldPos(2, 3, 2), null);
        Assert.Equal(CaptureReason.OutOfHeight, r.Reason);
        Assert.Null(r.Template);
    }

    [Fact]
    public void Capture_ThenPlace_RoundTripsContent()
    {
        var (w, b) = Setup((0, 0), (1, 0));
        w.SetBlock(new WorldPos(2, 5, 2), b.IdOf("base:stone"));
        w.SetBlock(new WorldPos(3, 5, 2), b.IdOf("base:stairs"), Facing.South);
        w.SetBlock(new WorldPos(2, 6, 3), b.IdOf("base:glass_pane"));
        var a = new WorldPos(2, 5, 2);
        var c = new WorldPos(4, 6, 4);
        var cap = StructureCapture.Capture(w, a, c, "rt").Template!;

        var dest = new WorldPos(18, 20, 5);
        Assert.True(StructurePlacer.Place(w, cap, 0, dest).IsOk);

        for (var y = 0; y <= 1; y++)
        for (var z = 0; z <= 2; z++)
        for (var x = 0; x <= 2; x++)
        {
            var src = new WorldPos(a.X + x, a.Y + y, a.Z + z);
            var dst = new WorldPos(dest.X + x, dest.Y + y, dest.Z + z);
            Assert.Equal(w.GetBlock(src), w.GetBlock(dst));
            Assert.Equal(w.GetFacing(src), w.GetFacing(dst));
        }
    }
}
