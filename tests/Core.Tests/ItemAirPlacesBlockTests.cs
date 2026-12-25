using SandBox.Core;

namespace Core.Tests;

// places_block に base:air を書いたアイテムは配置先に入れない（id 0 の空気が数字キーで選ばれるのを防ぐ）。
public class ItemAirPlacesBlockTests : IDisposable
{
    private readonly string _tmp = Path.Combine(Path.GetTempPath(), "item_air_" + Guid.NewGuid().ToString("N"));

    public void Dispose()
    {
        if (Directory.Exists(_tmp)) Directory.Delete(_tmp, true);
    }

    [Fact]
    public void ItemPlacingAir_IsNotPlaceableAndWarns()
    {
        var dir = Path.Combine(_tmp, "x", "items");
        Directory.CreateDirectory(dir);
        File.WriteAllText(Path.Combine(dir, "a.json"), "{\"id\":\"x:air_item\",\"places_block\":\"base:air\"}");
        var report = new LoadReport();
        var blocks = new BlockRegistry();
        var items = new ItemRegistry();
        new ModLoader(blocks, items, report).LoadMods(_tmp);
        Assert.True(items.TryIdOf("x:air_item", out var itemId));
        Assert.Null(items.Get(itemId).PlacesBlock);
        Assert.Single(report.Warnings);
    }
}
