using SandBox.Core;
using Xunit;

namespace Core.Tests;

// バグ探し用。PlayerState の持ち物の境界入力（個数の上限、直接書き込み、未登録 ID、枠の範囲外、保存と読込）を確かめる。
// 既存の PlayerInventoryTests / InventoryRoundTripEdgeTests / PlaceableSlotTests / ItemBarSlotsTests と重ならない入力だけを置く。
public class InventoryEdgeHuntTests
{
    private const string Stone = "base:stone_item";
    private const string Dirt = "base:dirt_item";
    private const string Wood = "base:wood_item";

    private static string TempPath() => Path.Combine(Path.GetTempPath(), "sbhunt_" + Guid.NewGuid() + ".json");

    private static WorldInfo InfoWith(IReadOnlyDictionary<string, int>? inventory) =>
        new(42, 1, 2, 3, 100, Inventory: inventory);

    // 期待: PlayerState.Inventory の summary「個数 0 や負の項目は残さない」。Inventory は読み取り専用なので、
    // IDictionary にキャストしても 0 は書けず、個数は変わらない。
    [Fact]
    public void DirectWriteZero_ToInventoryProperty_IsNotKept()
    {
        var player = new PlayerState(new WorldPos(0, 0, 0), statDefs: StatTestSupport.Base);
        player.Add(Stone, 3);

        var writable = (IDictionary<string, int>)player.Inventory;

        Assert.Throws<NotSupportedException>(() => writable[Stone] = 0);
        Assert.Equal(3, player.Count(Stone));
    }

    // 期待: 負の個数は書けないので、そのあと Add(2) すると 2 になる。
    [Fact]
    public void DirectWriteNegative_ThenAdd_CountStaysNonNegative()
    {
        var player = new PlayerState(new WorldPos(0, 0, 0), statDefs: StatTestSupport.Base);
        var writable = (IDictionary<string, int>)player.Inventory;

        Assert.Throws<NotSupportedException>(() => writable[Stone] = -3);
        player.Add(Stone, 2);

        Assert.Equal(2, player.Count(Stone));
    }

    // 期待: 上限（int.MaxValue）で止まる（Add の説明「合計は int の上限で止める」）。
    [Fact]
    public void Add_OverflowPastIntMax_ClampsAtIntMax()
    {
        var player = new PlayerState(new WorldPos(0, 0, 0), statDefs: StatTestSupport.Base);
        player.Add(Stone, int.MaxValue);

        player.Add(Stone, 1);

        Assert.Equal(int.MaxValue, player.Count(Stone));
    }

    // 期待: 持っていない項目を取り出すと false を返し、項目も作らない（空の項目を残さない）。
    [Fact]
    public void TryTake_OnAbsentItem_ReturnsFalseAndCreatesNoEntry()
    {
        var player = new PlayerState(new WorldPos(0, 0, 0), statDefs: StatTestSupport.Base);

        var ok = player.TryTake(Wood, 1);

        Assert.False(ok);
        Assert.False(player.Inventory.ContainsKey(Wood));
    }

    // 期待: 未登録 ID は PlayerState では拒否しない（登録の検査は別の層）。仕様に書きが無いので現状の動きを確かめる。
    [Fact]
    public void Add_UnregisteredItemId_IsKeptAsIs()
    {
        var player = new PlayerState(new WorldPos(0, 0, 0), statDefs: StatTestSupport.Base);

        player.Add("base:does_not_exist", 2);

        Assert.Equal(2, player.Count("base:does_not_exist"));
    }

    // 期待: 未登録 ID を含むインベントリも、保存と読込で値のまま戻る（読込側で捨てない）。
    [Fact]
    public void SaveThenLoad_UnregisteredItemId_KeepsCount()
    {
        var path = TempPath();
        try
        {
            var inventory = new Dictionary<string, int> { ["base:does_not_exist"] = 5, [Stone] = 1 };
            Assert.True(WorldInfoStore.Save(path, InfoWith(inventory)).Ok);

            var loaded = WorldInfoStore.Load(path);

            Assert.Equal(WorldInfoLoadStatus.Ok, loaded.Status);
            Assert.Equal(5, loaded.Info!.Inventory!["base:does_not_exist"]);
        }
        finally { File.Delete(path); }
    }

    // 期待: 個数 0 の項目を含む world.json は読込で破損扱いになる（FindInvalidValue）。
    [Fact]
    public void Load_FileWithZeroCountStack_IsNotOk()
    {
        var path = TempPath();
        try
        {
            Assert.True(WorldInfoStore.Save(path, InfoWith(new Dictionary<string, int> { [Stone] = 3 })).Ok);
            var json = File.ReadAllText(path);
            var edited = json.Replace("\"base:stone_item\":3", "\"base:stone_item\":0");
            Assert.NotEqual(json, edited);
            File.WriteAllText(path, edited);

            var loaded = WorldInfoStore.Load(path);

            Assert.NotEqual(WorldInfoLoadStatus.Ok, loaded.Status);
        }
        finally { File.Delete(path); }
    }

    // 期待: 体力は、死亡中（0）でなければ amount 分だけ戻る。int.MaxValue を渡しても最大値で止まる。
    [Fact]
    public void RestoreHealth_WithIntMaxValue_CapsAtMax()
    {
        var player = new PlayerState(new WorldPos(0, 0, 0), statDefs: StatTestSupport.Base, savedStats: new Dictionary<string, int> { ["health"] = 1 });

        player.AddStat("health", int.MaxValue);

        Assert.Equal(20, player.Stat("health"));
    }

    // 期待: 枠の数（9）より少ない設置候補のとき、範囲外の枠 index は null（何も選ばない）。
    [Fact]
    public void AtSlot_IndexBeyondShortList_ReturnsNull()
    {
        ushort[] placeable = { 10, 11, 12 };

        var result = PlaceableSlots.AtSlot(placeable, 5);

        Assert.Null(result);
    }

    // 期待: 枠に無い（10 件目の）ブロックは中クリックで選ばれず null。
    [Fact]
    public void IndexOf_TenthPlaceable_ReturnsNull()
    {
        var placeable = Enumerable.Range(10, 10).Select(i => (ushort)i).ToArray();

        Assert.Null(PlaceableSlots.IndexOf(placeable, (ushort)19));
    }

    // 期待: 枠の数を超える選択は、バーの枠 index を返さない（ItemBarSlots.SelectedIndex は null）。
    [Fact]
    public void SelectedIndex_TenthSlotNotInBar_ReturnsNull()
    {
        var slots = Enumerable.Range(10, 10).Select(i => (ushort)i).ToList();

        Assert.Null(ItemBarSlots.SelectedIndex(slots, (ushort)19));
    }

    // 期待: 個数の上限で持っている項目を全部取り出せる（int.MaxValue 個を TryTake すると項目が消える）。
    [Fact]
    public void TryTake_EntireMaxStack_RemovesEntry()
    {
        var player = new PlayerState(new WorldPos(0, 0, 0), new Dictionary<string, int> { [Stone] = int.MaxValue }, statDefs: StatTestSupport.Base);

        Assert.True(player.TryTake(Stone, int.MaxValue));

        Assert.False(player.Inventory.ContainsKey(Stone));
    }

    // 期待: コンストラクタに渡した辞書を後から変えても、プレイヤーの持ち物は変わらない（コピーして持つ）。
    [Fact]
    public void Constructor_CopiesInventory_SourceChangesDoNotLeak()
    {
        var source = new Dictionary<string, int> { [Stone] = 4 };
        var player = new PlayerState(new WorldPos(0, 0, 0), source, statDefs: StatTestSupport.Base);

        source[Stone] = 99;

        Assert.Equal(4, player.Count(Stone));
    }
}
