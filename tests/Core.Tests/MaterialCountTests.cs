using System.Threading;
using SandBox.Core;
using Xunit;

namespace Core.Tests;

public class MaterialCountTests
{
    /// <summary>f を別スレッドで走らせ、時間内に戻らなければ失敗にする（無限ループの検出用）。</summary>
    private static MaterialCountResult RunWithTimeout(Func<MaterialCountResult> f, int milliseconds)
    {
        MaterialCountResult? result = null;
        Exception? error = null;
        var thread = new Thread(() =>
        {
            try { result = f(); }
            catch (Exception e) { error = e; }
        }) { IsBackground = true };
        thread.Start();
        if (!thread.Join(milliseconds))
            Assert.Fail($"{milliseconds} ms 以内に戻らなかった（座標が int の上限で折り返し、数え上げのループが終わらない）");
        if (error is not null) throw error;
        return result!;
    }

    [Fact]
    public void Count_AtIntMaxValueCoordinate_WithLoadedChunk_ReturnsFinitelyAndRejects()
    {
        // X が int.MaxValue を含むチャンクを読み込んだ状態。範囲の整数上限を越えて x++ が折り返すと、
        // 体積の検証は通ったまま数え上げのループが終わらない。箱は空気だけなので、正しく拒否されれば Total は 0 のまま。
        var (blocks, behaviors, _) = StructureTestKit.LoadRealMods();
        var (w, _) = StructureTestKit.NewWorld(blocks, behaviors, (int.MaxValue >> 4, 0));

        var r = RunWithTimeout(() => MaterialCount.Count(
            w,
            new WorldPos(int.MaxValue - 1, 5, 0),
            new WorldPos(int.MaxValue, 5, 0)), 10_000);

        Assert.NotEqual(MaterialReason.Ok, r.Reason);
        Assert.Equal(0, r.Total);
    }

    private static (World World, BlockRegistry Blocks) Setup()
    {
        var (blocks, behaviors, _) = StructureTestKit.LoadRealMods();
        var (world, _) = StructureTestKit.NewWorld(blocks, behaviors, (0, 0));
        return (world, blocks);
    }

    [Fact]
    public void Count_EmptyBox_GivesEmptyList()
    {
        var (w, _) = Setup();
        var r = MaterialCount.Count(w, new WorldPos(1, 5, 1), new WorldPos(3, 6, 3));
        Assert.Equal(MaterialReason.Ok, r.Reason);
        Assert.Equal(0, r.Total);
        Assert.Empty(r.Entries);
    }

    [Fact]
    public void Count_DifferentBlocks_CountedPerId()
    {
        var (w, b) = Setup();
        var stone = b.IdOf("base:stone");
        var brick = b.IdOf("base:brick");
        w.SetBlock(new WorldPos(2, 5, 2), stone);
        w.SetBlock(new WorldPos(3, 5, 2), stone);
        w.SetBlock(new WorldPos(4, 5, 2), stone);
        w.SetBlock(new WorldPos(2, 5, 3), brick);
        w.SetBlock(new WorldPos(3, 5, 3), brick);

        var r = MaterialCount.Count(w, new WorldPos(2, 5, 2), new WorldPos(4, 5, 3));

        Assert.Equal(MaterialReason.Ok, r.Reason);
        Assert.Equal(5, r.Total);
        Assert.Equal(
            new[] { new MaterialEntry("base:stone", 3), new MaterialEntry("base:brick", 2) },
            r.Entries);
    }

    [Fact]
    public void Count_ExcludesAir()
    {
        var (w, b) = Setup();
        w.SetBlock(new WorldPos(2, 5, 2), b.IdOf("base:stone"));

        var r = MaterialCount.Count(w, new WorldPos(1, 5, 1), new WorldPos(3, 5, 3));

        Assert.Equal(MaterialReason.Ok, r.Reason);
        Assert.Equal(1, r.Total);
        Assert.Single(r.Entries);
        Assert.Equal(new MaterialEntry("base:stone", 1), r.Entries[0]);
        Assert.DoesNotContain(r.Entries, e => e.Block == "base:air");
    }

    [Fact]
    public void Count_VolumeOverFillLimit_Refused()
    {
        var (w, _) = Setup();
        // 32 × 16 × 65 = 33280 セル。FillLimits.MaxVolume（32768）を超える。
        var r = MaterialCount.Count(w, new WorldPos(0, 0, 0), new WorldPos(31, 15, 64));
        Assert.Equal(MaterialReason.TooLarge, r.Reason);
        Assert.Equal(0, r.Total);
        Assert.Empty(r.Entries);
    }

    [Fact]
    public void Count_RangePartlyInUnloadedChunk_ChunkNotLoaded()
    {
        var (w, b) = Setup();
        // チャンク (0,0) は読み込み済み（x 0..15）。範囲の x 14..17 は、x 16 以降の未読込チャンク (1,0) にかかる。
        w.SetBlock(new WorldPos(14, 5, 0), b.IdOf("base:stone"));

        var r = MaterialCount.Count(w, new WorldPos(14, 5, 0), new WorldPos(17, 5, 1));

        Assert.Equal(MaterialReason.ChunkNotLoaded, r.Reason);
        // 読み込み済みの部分に石があっても数えず、Count の値（合計 1）は返さない。
        Assert.Equal(0, r.Total);
        Assert.Empty(r.Entries);
    }

    [Fact]
    public void Count_RangeOutsideHeight_OutOfHeight()
    {
        var (w, _) = Setup();

        // y が 0 未満にかかる
        var below = MaterialCount.Count(w, new WorldPos(0, -1, 0), new WorldPos(1, 5, 1));
        Assert.Equal(MaterialReason.OutOfHeight, below.Reason);
        Assert.Equal(0, below.Total);
        Assert.Empty(below.Entries);

        // y が 256 以上にかかる（高さは 0..255）
        var above = MaterialCount.Count(w, new WorldPos(0, 250, 0), new WorldPos(1, Chunk.Height, 1));
        Assert.Equal(MaterialReason.OutOfHeight, above.Reason);
        Assert.Equal(0, above.Total);
        Assert.Empty(above.Entries);
    }

    [Fact]
    public void Count_VolumeExactlyAtFillLimit_Accepted()
    {
        var (w, _) = Setup();
        // 16 × 256 × 8 = 32768 セル（FillLimits.MaxVolume と同じ）。チャンク (0,0) の中に収まる。
        var r = MaterialCount.Count(w, new WorldPos(0, 0, 0), new WorldPos(15, 255, 7));

        Assert.Equal(MaterialReason.Ok, r.Reason);
        Assert.Equal(new StructureSize(16, 256, 8), r.Size);
        Assert.Equal(0, r.Total);
    }
}
