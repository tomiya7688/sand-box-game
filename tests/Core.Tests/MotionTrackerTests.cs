using SandBox.Core;
using Xunit;

namespace Core.Tests;

public class MotionTrackerTests
{
    private static MotionRecord Rec(WorldPos from, WorldPos to, long startTick = 0, int ticks = 2) =>
        new(from, to, 1, startTick, ticks);

    [Fact]
    public void Add_StoresRecord()
    {
        var tracker = new MotionTracker();
        var r = Rec(new WorldPos(0, 0, 0), new WorldPos(1, 0, 0));

        tracker.Add(r);

        Assert.Single(tracker.Records);
        Assert.Equal(r, tracker.Records[0]);
    }

    [Fact]
    public void Prune_RemovesExpiredAndReturnsThem()
    {
        var tracker = new MotionTracker();
        var r = Rec(new WorldPos(0, 0, 0), new WorldPos(1, 0, 0), startTick: 10, ticks: 2);
        tracker.Add(r);

        var early = tracker.Prune(11);
        Assert.Empty(early);
        Assert.Single(tracker.Records);

        var expired = tracker.Prune(12);
        Assert.Empty(tracker.Records);
        Assert.Single(expired);
        Assert.Equal(r, expired[0]);
    }

    [Fact]
    public void Prune_NothingExpired_DoesNotChangeVersion()
    {
        var tracker = new MotionTracker();
        tracker.Add(Rec(new WorldPos(0, 0, 0), new WorldPos(1, 0, 0), startTick: 10, ticks: 5));
        int before = tracker.Version;

        var removed = tracker.Prune(11);

        Assert.Empty(removed);
        Assert.Equal(before, tracker.Version);
    }

    [Fact]
    public void RemoveChunk_DropsRecordsTouchingChunk()
    {
        var tracker = new MotionTracker();
        var chunkA = new ChunkPos(0, 0);
        var chunkB = new ChunkPos(1, 0);
        var fromA = new WorldPos(2, 0, 2);      // chunk A
        var toB = new WorldPos(17, 0, 2);       // chunk B
        var otherFrom = new WorldPos(40, 0, 40); // chunk (2, 2)
        var otherTo = new WorldPos(41, 0, 40);   // chunk (2, 2)

        tracker.Add(Rec(fromA, toB));
        tracker.Add(Rec(new WorldPos(3, 0, 3), new WorldPos(4, 0, 3)));   // A only
        tracker.Add(Rec(new WorldPos(18, 0, 2), new WorldPos(19, 0, 2))); // B only
        tracker.Add(Rec(otherFrom, otherTo));

        int removed = tracker.RemoveChunk(chunkA);

        Assert.Equal(2, removed);
        Assert.Equal(2, tracker.Records.Count);
        Assert.DoesNotContain(tracker.Records, r => r.From.Chunk == chunkA || r.To.Chunk == chunkA);

        int removedB = tracker.RemoveChunk(chunkB);
        Assert.Equal(1, removedB);
        Assert.Single(tracker.Records);
        Assert.Equal(otherFrom, tracker.Records[0].From);
    }

    [Fact]
    public void Records_IsReadOnlyView()
    {
        var tracker = new MotionTracker();
        tracker.Add(Rec(new WorldPos(0, 0, 0), new WorldPos(1, 0, 0)));

        Assert.IsNotType<System.Collections.Generic.List<MotionRecord>>(tracker.Records);

        // Writing through the view must be rejected and must not change the records.
        var extra = Rec(new WorldPos(2, 0, 0), new WorldPos(3, 0, 0));
        Assert.Throws<NotSupportedException>(() =>
            ((System.Collections.Generic.ICollection<MotionRecord>)tracker.Records).Add(extra));
        Assert.Single(tracker.Records);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(21)]
    public void Add_InvalidTicks_Throws(int ticks)
    {
        var tracker = new MotionTracker();

        Assert.Throws<ArgumentOutOfRangeException>(() =>
            tracker.Add(Rec(new WorldPos(0, 0, 0), new WorldPos(1, 0, 0), ticks: ticks)));
    }

    [Fact]
    public void Add_TicksAtMax_DoesNotThrow()
    {
        // 上限 MaxTicks（20）ちょうどは受理する。21 の拒否（Add_InvalidTicks_Throws）とペア。
        var tracker = new MotionTracker();

        tracker.Add(Rec(new WorldPos(0, 0, 0), new WorldPos(1, 0, 0), ticks: MotionTracker.MaxTicks));

        Assert.Equal(MotionTracker.MaxTicks, Assert.Single(tracker.Records).Ticks);
    }

    [Fact]
    public void Version_IncreasesOnEveryChange()
    {
        var tracker = new MotionTracker();
        int v0 = tracker.Version;

        tracker.Add(Rec(new WorldPos(0, 0, 0), new WorldPos(1, 0, 0), startTick: 0, ticks: 1));
        int v1 = tracker.Version;
        Assert.True(v1 > v0);

        tracker.Prune(1);
        int v2 = tracker.Version;
        Assert.True(v2 > v1);

        tracker.Add(Rec(new WorldPos(0, 0, 0), new WorldPos(5, 0, 0)));
        int v3 = tracker.Version;
        Assert.True(v3 > v2);

        tracker.RemoveChunk(new ChunkPos(0, 0));
        int v4 = tracker.Version;
        Assert.True(v4 > v3);

        // Removing nothing must not change the version.
        tracker.RemoveChunk(new ChunkPos(50, 50));
        Assert.Equal(v4, tracker.Version);
    }

    [Fact]
    public void TryFindTo_FindsByDestination()
    {
        var tracker = new MotionTracker();
        var dest = new WorldPos(7, 1, 7);
        tracker.Add(Rec(new WorldPos(6, 1, 7), dest, startTick: 0));
        var later = Rec(new WorldPos(8, 1, 7), dest, startTick: 5);
        tracker.Add(later);

        Assert.True(tracker.TryFindTo(dest, out var found));
        Assert.Equal(later, found);

        Assert.False(tracker.TryFindTo(new WorldPos(0, 0, 0), out _));
    }

    [Fact]
    public void SlideOffset_AtStart_IsFromMinusTo()
    {
        var r = Rec(new WorldPos(10, 4, 3), new WorldPos(12, 4, 1), ticks: 2);

        Assert.Equal(new Vec3(-2f, 0f, 2f), r.SlideOffset(0));
    }

    [Fact]
    public void SlideOffset_AtHalf_IsHalf()
    {
        var r = Rec(new WorldPos(10, 4, 3), new WorldPos(12, 4, 1), ticks: 2);

        Assert.Equal(new Vec3(-1f, 0f, 1f), r.SlideOffset(1));
    }

    [Fact]
    public void SlideOffset_PastEnd_IsZero()
    {
        var r = Rec(new WorldPos(10, 4, 3), new WorldPos(12, 4, 1), ticks: 2);

        Assert.Equal(new Vec3(0f, 0f, 0f), r.SlideOffset(2));
        Assert.Equal(new Vec3(0f, 0f, 0f), r.SlideOffset(5));
        // Negative elapsed time clamps to t = 0, i.e. the start position.
        Assert.Equal(new Vec3(-2f, 0f, 2f), r.SlideOffset(-3));
    }
}
