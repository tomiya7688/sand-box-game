using SandBox.Core;
using Xunit;

namespace Core.Tests;

public class StructureSelectionTests
{
    private static StructureEntry Entry(string id)
    {
        StructureTemplate.TryCreate(null, new StructureSize(1, 1, 1),
            new[] { new StructureCell(0, 0, 0, "base:stone", null) }, null, out var t, out _);
        return new StructureEntry(id, id, t!, false);
    }

    [Fact]
    public void Toggle_FlipsActive()
    {
        var s = new StructureSelection();
        Assert.False(s.Active);
        s.ToggleMode();
        Assert.True(s.Active);
        s.ToggleMode();
        Assert.False(s.Active);
    }

    [Fact]
    public void Cycle_WrapsThroughEntries()
    {
        var s = new StructureSelection();
        s.Cycle(3);
        Assert.Equal(0, s.Index);
        s.Cycle(3);
        Assert.Equal(1, s.Index);
        s.Cycle(3);
        Assert.Equal(2, s.Index);
        s.Cycle(3);
        Assert.Equal(0, s.Index);
    }

    [Fact]
    public void Cycle_WithNoEntries_IndexIsMinusOne()
    {
        var s = new StructureSelection();
        s.Cycle(0);
        Assert.Equal(-1, s.Index);
    }

    [Fact]
    public void Rotate_CyclesZeroToThreeAndBack()
    {
        var s = new StructureSelection();
        Assert.Equal(0, s.QuarterTurns);
        s.Rotate(); Assert.Equal(1, s.QuarterTurns);
        s.Rotate(); Assert.Equal(2, s.QuarterTurns);
        s.Rotate(); Assert.Equal(3, s.QuarterTurns);
        s.Rotate(); Assert.Equal(0, s.QuarterTurns);
    }

    [Fact]
    public void Selected_ReturnsNullWhenIndexOutOfRange()
    {
        var s = new StructureSelection();
        var three = new[] { Entry("user:a"), Entry("user:b"), Entry("user:c") };
        s.Cycle(3); s.Cycle(3); s.Cycle(3);
        Assert.Equal("user:c", s.Selected(three)!.Id);
        Assert.Null(s.Selected(new[] { Entry("user:a") }));
        Assert.Null(new StructureSelection().Selected(three));
    }

    [Fact]
    public void PushCorner_FirstSetsAAndSecondReturnsBox()
    {
        var s = new StructureSelection();
        var a = new WorldPos(1, 2, 3);
        var b = new WorldPos(4, 5, 6);
        Assert.Null(s.PushCorner(a));
        Assert.Equal(a, s.CornerA);
        var box = s.PushCorner(b);
        Assert.Equal((a, b), box);
        Assert.Null(s.CornerA);
    }

    [Fact]
    public void PushCorner_ThirdStartsOver()
    {
        var s = new StructureSelection();
        s.PushCorner(new WorldPos(1, 1, 1));
        s.PushCorner(new WorldPos(2, 2, 2));
        var c = new WorldPos(7, 8, 9);
        Assert.Null(s.PushCorner(c));
        Assert.Equal(c, s.CornerA);
    }

    [Fact]
    public void ToggleMode_ClearsPendingCorner()
    {
        var s = new StructureSelection();
        s.PushCorner(new WorldPos(1, 1, 1));
        s.ToggleMode();
        s.ToggleMode();
        Assert.Null(s.CornerA);
    }

    [Fact]
    public void Describe_ShowsNameAndDegrees()
    {
        var s = new StructureSelection();
        var list = new[] { Entry("base:cottage") };
        s.Cycle(1);
        s.Rotate();
        Assert.Equal("構造物: base:cottage（90度）", s.Describe(list));
        Assert.Equal("構造物: なし", s.Describe(Array.Empty<StructureEntry>()));
    }

    [Fact]
    public void KeepSelectionById_FollowsIdWhenListReorders()
    {
        var s = new StructureSelection();
        s.Cycle(2);
        Assert.Equal("base:cottage", s.Selected(new[] { Entry("base:cottage"), Entry("base:hut") })!.Id);
        var after = new[] { Entry("user:new"), Entry("base:cottage"), Entry("base:hut") };
        s.KeepSelectionById("base:cottage", after);
        Assert.Equal("base:cottage", s.Selected(after)!.Id);
    }

    [Fact]
    public void KeepSelectionById_IdGone_KeepsOldIndexClamped()
    {
        var s = new StructureSelection();
        s.Cycle(3); s.Cycle(3); s.Cycle(3);
        s.KeepSelectionById("user:c", new[] { Entry("user:a"), Entry("user:b") });
        Assert.Equal(1, s.Index);
        s.KeepSelectionById("user:x", Array.Empty<StructureEntry>());
        Assert.Equal(-1, s.Index);
    }

    [Fact]
    public void KeepSelectionById_NullId_LeavesIndex()
    {
        var s = new StructureSelection();
        s.KeepSelectionById(null, new[] { Entry("user:a") });
        Assert.Equal(-1, s.Index);
    }
}
