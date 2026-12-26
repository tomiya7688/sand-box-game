using SandBox.Core;
using Xunit;

namespace Core.Tests;

// 新しいワールドだけ terrain-1 を選ぶ（設計 §5.1）。読めない world.json は復旧待ちとして flat のまま。
public class WorldGenSelectionTests
{
    private static WorldInfoLoadResult Ok(string? generator) =>
        new(WorldInfoLoadStatus.Ok, new WorldInfo(1, 0, 0, 0, 0, generator));

    [Fact]
    public void NewWorld_NoWorldJsonAndNoChunks_UsesTerrainTwo()
    {
        var load = new WorldInfoLoadResult(WorldInfoLoadStatus.Missing, null);
        Assert.Equal("terrain-2", WorldGenSelection.Choose(load));
    }

    [Fact]
    public void ExistingWorld_WithoutGenerator_UsesFlat()
    {
        Assert.Equal(WorldGeneratorNames.Flat, WorldGenSelection.Choose(Ok(null)));
    }

    [Fact]
    public void ExistingWorld_FlatGenerator_UsesFlat()
    {
        Assert.Equal(WorldGeneratorNames.Flat, WorldGenSelection.Choose(Ok("flat")));
    }

    [Fact]
    public void ExistingWorld_SavedAsTerrainOne_KeepsTerrainOne()
    {
        Assert.Equal("terrain-1", WorldGenSelection.Choose(Ok("terrain-1")));
    }

    [Fact]
    public void UnknownGenerator_UsesFlat()
    {
        Assert.Equal(WorldGeneratorNames.Flat, WorldGenSelection.Choose(Ok("noise")));
    }

    [Fact]
    public void UnreadableWorldJson_WaitsForRecoveryAndShowsFlat()
    {
        var load = new WorldInfoLoadResult(WorldInfoLoadStatus.Unreadable, null, "x.corrupt-1", "壊れている");
        Assert.Equal(WorldGeneratorNames.Flat, WorldGenSelection.Choose(load));
    }
}
