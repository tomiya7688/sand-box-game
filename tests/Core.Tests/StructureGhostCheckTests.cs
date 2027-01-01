using SandBox.Core;
using Xunit;

namespace Core.Tests;

// 構造物の予告の判定を、いつ作り直すか（#136: アートエディタの開閉直後に古い判定を使わない）。
public class StructureGhostCheckTests
{
    private static readonly WorldPos Here = new(1, 2, 3);
    private static readonly WorldPos There = new(4, 5, 6);

    [Fact]
    public void Fresh_NeedsCheck()
    {
        Assert.True(new StructureGhostCheck().NeedsCheck(Here, shapeChanged: false));
    }

    [Fact]
    public void SamePositionAndShape_WithinInterval_UsesStoredResult()
    {
        var check = new StructureGhostCheck();
        check.Store(Here, null);
        check.Advance(StructureGhostCheck.RecheckSeconds / 2);
        Assert.False(check.NeedsCheck(Here, shapeChanged: false));
    }

    [Fact]
    public void SamePosition_RechecksAfterTheInterval()
    {
        var check = new StructureGhostCheck();
        check.Store(Here, null);
        check.Advance(StructureGhostCheck.RecheckSeconds);
        Assert.True(check.NeedsCheck(Here, shapeChanged: false));
    }

    [Fact]
    public void MovedTarget_NeedsCheck()
    {
        var check = new StructureGhostCheck();
        check.Store(Here, null);
        Assert.True(check.NeedsCheck(There, shapeChanged: false));
    }

    [Fact]
    public void ShapeChanged_NeedsCheck()
    {
        var check = new StructureGhostCheck();
        check.Store(Here, null);
        Assert.True(check.NeedsCheck(Here, shapeChanged: true));
    }

    [Fact]
    public void AfterForget_TheSamePositionIsCheckedAgainAtOnce()
    {
        // #136: アートエディタを閉じた直後、同じ位置・形でも古い判定を使わない。
        var check = new StructureGhostCheck();
        check.Store(Here, null);

        check.Forget();

        Assert.True(check.NeedsCheck(Here, shapeChanged: false));
        Assert.Null(check.Target);
        Assert.Null(check.Result);
    }

    [Fact]
    public void Store_KeepsTheTargetAndResetsTheInterval()
    {
        var check = new StructureGhostCheck();
        check.Store(Here, null);
        check.Advance(StructureGhostCheck.RecheckSeconds * 2);

        check.Store(Here, null);

        Assert.Equal(Here, check.Target);
        Assert.False(check.NeedsCheck(Here, shapeChanged: false));
    }
}
