using SandBox.Core;
using Xunit;

namespace Core.Tests;

// #179: 「置く向き」の表示は、右クリックで実際に置かれるときだけ出す（扉などの操作対象や置けない先では出さない）。
public class PlacementHintRuleTests
{
    [Fact]
    public void ShowsFacing_WhenBlockFacesAndPlacementWillHappen()
    {
        Assert.True(PlacementHintRule.ShowsFacing(hasFacing: true, hasPlaceTarget: true, interactTarget: false, canPlace: true));
    }

    [Fact]
    public void Hidden_WhenBlockHasNoFacing()
    {
        Assert.False(PlacementHintRule.ShowsFacing(hasFacing: false, hasPlaceTarget: true, interactTarget: false, canPlace: true));
    }

    [Fact]
    public void Hidden_WhenNothingToPlaceAgainst()
    {
        Assert.False(PlacementHintRule.ShowsFacing(hasFacing: true, hasPlaceTarget: false, interactTarget: false, canPlace: true));
    }

    [Fact]
    public void Hidden_WhenLookingAtInteractTarget()
    {
        // 扉などに向けた右クリックは設置ではなく操作になるので、向きを出さない
        Assert.False(PlacementHintRule.ShowsFacing(hasFacing: true, hasPlaceTarget: true, interactTarget: true, canPlace: true));
    }

    [Fact]
    public void Hidden_WhenTargetCannotBePlaced()
    {
        Assert.False(PlacementHintRule.ShowsFacing(hasFacing: true, hasPlaceTarget: true, interactTarget: false, canPlace: false));
    }
}
