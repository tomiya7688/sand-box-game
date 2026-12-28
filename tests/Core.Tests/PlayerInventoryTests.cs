using SandBox.Core;
using Xunit;

namespace Core.Tests;

/// <summary>
/// PlayerState のインベントリ（データのみ。UI・レシピは対象外）。アイテム ID（例: "base:stone_item"）ごとの個数。
/// 保存は world.json の任意項目 "Inventory"。省略された古い保存は空のインベントリとして読む。
/// </summary>
public class PlayerInventoryTests
{
    private const string Stone = "base:stone_item";

    private static string TempPath() => Path.Combine(Path.GetTempPath(), "sbtest_" + Guid.NewGuid() + ".json");

    [Fact]
    public void Add_ThenCount_ReturnsAddedAmount()
    {
        var player = new PlayerState(new WorldPos(0, 0, 0), statDefs: StatTestSupport.Base);

        player.Add(Stone, 3);
        player.Add(Stone, 2);

        Assert.Equal(5, player.Count(Stone));
        Assert.Equal(0, player.Count("base:dirt_item"));
    }

    [Fact]
    public void TryTake_WithEnoughItems_RemovesAndReturnsTrue()
    {
        var player = new PlayerState(new WorldPos(0, 0, 0), statDefs: StatTestSupport.Base);
        player.Add(Stone, 5);

        var ok = player.TryTake(Stone, 2);

        Assert.True(ok);
        Assert.Equal(3, player.Count(Stone));
    }

    [Fact]
    public void TryTake_WithTooFew_ReturnsFalseAndLeavesCount()
    {
        var player = new PlayerState(new WorldPos(0, 0, 0), statDefs: StatTestSupport.Base);
        player.Add(Stone, 2);

        var ok = player.TryTake(Stone, 3);

        Assert.False(ok);
        Assert.Equal(2, player.Count(Stone));
    }

    [Fact]
    public void Add_WithZero_Throws()
    {
        var player = new PlayerState(new WorldPos(0, 0, 0), statDefs: StatTestSupport.Base);

        Assert.Throws<ArgumentOutOfRangeException>(() => player.Add(Stone, 0));
        Assert.Equal(0, player.Count(Stone));
    }

    [Fact]
    public void Add_WithNegative_Throws()
    {
        var player = new PlayerState(new WorldPos(0, 0, 0), statDefs: StatTestSupport.Base);

        Assert.Throws<ArgumentOutOfRangeException>(() => player.Add(Stone, -1));
    }

    [Fact]
    public void OldSaveWithoutInventoryField_LoadsWithEmptyInventory()
    {
        var path = TempPath();
        try
        {
            // Inventory の項目を持たない、従来形式の world.json
            File.WriteAllText(path, "{\"Seed\":42,\"PlayerX\":1,\"PlayerY\":2,\"PlayerZ\":3,\"TickCount\":100}");

            var loaded = WorldInfoStore.Load(path);

            Assert.Equal(WorldInfoLoadStatus.Ok, loaded.Status);
            var player = new PlayerState(new WorldPos(0, 0, 0), loaded.Info!.Inventory, statDefs: StatTestSupport.Base);
            Assert.Empty(player.Inventory);
            Assert.Equal(0, player.Count(Stone));
        }
        finally { File.Delete(path); }
    }

    [Fact]
    public void Inventory_RoundTripsThroughWorldInfo()
    {
        var path = TempPath();
        try
        {
            var inventory = new Dictionary<string, int> { [Stone] = 7, ["base:dirt_item"] = 1 };
            Assert.True(WorldInfoStore.Save(path, new WorldInfo(42, 1, 2, 3, 100, Inventory: inventory)).Ok);

            var loaded = WorldInfoStore.Load(path);

            Assert.Equal(WorldInfoLoadStatus.Ok, loaded.Status);
            var player = new PlayerState(new WorldPos(0, 0, 0), loaded.Info!.Inventory, statDefs: StatTestSupport.Base);
            Assert.Equal(7, player.Count(Stone));
            Assert.Equal(1, player.Count("base:dirt_item"));
        }
        finally { File.Delete(path); }
    }
}
