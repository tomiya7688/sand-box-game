using SandBox.Core;
using Xunit;

namespace Core.Tests;

// 持ち物の保存と読込の境界（空の項目、個数 0、個数の上限、項目の順序）。
// PlayerInventoryTests にある基本の往復（Add / TryTake / 省略された旧形式）とは重ねない。
public class InventoryRoundTripEdgeTests
{
    private const string Stone = "base:stone_item";
    private const string Dirt = "base:dirt_item";
    private const string Wood = "base:wood_item";

    private static string TempPath() => Path.Combine(Path.GetTempPath(), "sbtest_" + Guid.NewGuid() + ".json");

    private static WorldInfo InfoWith(IReadOnlyDictionary<string, int>? inventory) =>
        new(42, 1, 2, 3, 100, Inventory: inventory);

    [Fact]
    public void EmptySlot_RemovedByTryTake_IsNotWrittenAndLoadsAsZero()
    {
        var path = TempPath();
        try
        {
            // 石を 2 個持ち、全部使う。空になった項目はインベントリに残らない。
            var player = new PlayerState(new WorldPos(0, 0, 0), statDefs: StatTestSupport.Base);
            player.Add(Stone, 2);
            player.Add(Dirt, 1);
            Assert.True(player.TryTake(Stone, 2));

            Assert.Equal(0, player.Count(Stone));
            Assert.False(player.Inventory.ContainsKey(Stone));

            Assert.True(WorldInfoStore.Save(path, InfoWith(player.Inventory)).Ok);
            var loaded = WorldInfoStore.Load(path);

            Assert.Equal(WorldInfoLoadStatus.Ok, loaded.Status);
            Assert.NotNull(loaded.Info!.Inventory);
            Assert.False(loaded.Info.Inventory!.ContainsKey(Stone));

            var restored = new PlayerState(new WorldPos(0, 0, 0), loaded.Info.Inventory, statDefs: StatTestSupport.Base);
            Assert.Equal(0, restored.Count(Stone));
            Assert.Equal(1, restored.Count(Dirt));
            Assert.Single(restored.Inventory);
        }
        finally { File.Delete(path); }
    }

    [Fact]
    public void EmptyInventory_SavedAsEmptyObject_LoadsAsEmpty()
    {
        var path = TempPath();
        try
        {
            var player = new PlayerState(new WorldPos(0, 0, 0), statDefs: StatTestSupport.Base);

            Assert.True(WorldInfoStore.Save(path, InfoWith(player.Inventory)).Ok);
            var loaded = WorldInfoStore.Load(path);

            Assert.Equal(WorldInfoLoadStatus.Ok, loaded.Status);
            var restored = new PlayerState(new WorldPos(0, 0, 0), loaded.Info!.Inventory, statDefs: StatTestSupport.Base);
            Assert.Empty(restored.Inventory);
            Assert.Equal(0, restored.Count(Stone));
        }
        finally { File.Delete(path); }
    }

    [Fact]
    public void ZeroCountStack_WorldInfoSave_IsRefusedAndNoFileIsWritten()
    {
        var path = TempPath();
        try
        {
            // 個数 0 の項目は読込でも破損扱いになるため、保存側も書かずに失敗を返す（FindInvalidValue）。
            var inventory = new Dictionary<string, int> { [Stone] = 0 };

            var result = WorldInfoStore.Save(path, InfoWith(inventory));

            Assert.False(result.Ok);
            Assert.False(File.Exists(path));
        }
        finally { File.Delete(path); }
    }

    // 期待は PlayerState.Inventory の summary（「個数 0 の項目は残さない」）。
    // 現在の実装は、コンストラクタで渡された 0 個の項目をそのまま Inventory に入れるため、この検査は失敗する想定。
    [Fact]
    public void ZeroCountStack_PassedToPlayerStateConstructor_IsNotKept()
    {
        var player = new PlayerState(new WorldPos(0, 0, 0), new Dictionary<string, int> { [Stone] = 0 }, statDefs: StatTestSupport.Base);

        Assert.False(player.Inventory.ContainsKey(Stone));
        Assert.Empty(player.Inventory);
    }

    // 負の個数は破損データ。保存側（WorldInfoStore.Save）は負の個数を拒否するため、読込側も残さない。
    [Fact]
    public void NegativeCountStack_PassedToPlayerStateConstructor_IsNotKept()
    {
        var player = new PlayerState(new WorldPos(0, 0, 0), new Dictionary<string, int> { [Stone] = -3 }, statDefs: StatTestSupport.Base);

        Assert.False(player.Inventory.ContainsKey(Stone));
        Assert.Empty(player.Inventory);
    }

    [Fact]
    public void NegativeCountStack_ThenAdd_DoesNotProduceNegativeCount()
    {
        var player = new PlayerState(new WorldPos(0, 0, 0), new Dictionary<string, int> { [Stone] = -3 }, statDefs: StatTestSupport.Base);

        player.Add(Stone, 2);

        Assert.Equal(2, player.Count(Stone));
        Assert.True(player.Count(Stone) >= 0);
    }

    [Fact]
    public void MaxCountStack_SaveThenLoad_KeepsIntMaxValue()
    {
        var path = TempPath();
        try
        {
            // Add は int の上限で止める。その上限の値が保存と読込で変わらないこと。
            var player = new PlayerState(new WorldPos(0, 0, 0), statDefs: StatTestSupport.Base);
            player.Add(Stone, int.MaxValue);
            player.Add(Stone, 1);
            Assert.Equal(int.MaxValue, player.Count(Stone));

            Assert.True(WorldInfoStore.Save(path, InfoWith(player.Inventory)).Ok);
            var loaded = WorldInfoStore.Load(path);

            Assert.Equal(WorldInfoLoadStatus.Ok, loaded.Status);
            var restored = new PlayerState(new WorldPos(0, 0, 0), loaded.Info!.Inventory, statDefs: StatTestSupport.Base);
            Assert.Equal(int.MaxValue, restored.Count(Stone));
        }
        finally { File.Delete(path); }
    }

    [Fact]
    public void SaveThenLoad_KeepsItemOrder()
    {
        var path = TempPath();
        try
        {
            // 項目の並びは保存時の順（Dictionary の挿入順）のまま読み戻されること。
            var inventory = new Dictionary<string, int>
            {
                [Wood] = 3,
                [Stone] = 7,
                [Dirt] = 1,
            };

            Assert.True(WorldInfoStore.Save(path, InfoWith(inventory)).Ok);
            var loaded = WorldInfoStore.Load(path);

            Assert.Equal(WorldInfoLoadStatus.Ok, loaded.Status);
            Assert.Equal(new[] { Wood, Stone, Dirt }, loaded.Info!.Inventory!.Keys.ToArray());
            Assert.Equal(new[] { 3, 7, 1 }, loaded.Info.Inventory!.Values.ToArray());

            var restored = new PlayerState(new WorldPos(0, 0, 0), loaded.Info.Inventory, statDefs: StatTestSupport.Base);
            Assert.Equal(new[] { Wood, Stone, Dirt }, restored.Inventory.Keys.ToArray());
        }
        finally { File.Delete(path); }
    }
}
