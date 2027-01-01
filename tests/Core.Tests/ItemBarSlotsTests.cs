using SandBox.Core;
using Xunit;

namespace Core.Tests;

public class ItemBarSlotsTests
{
    [Fact]
    public void FromItems_KeepsItemOrderAndSkipsItemsWithoutBlock()
    {
        ushort?[] places = { 10, null, 12, 10, 11 };
        Assert.Equal(new ushort[] { 10, 12, 11 }, ItemBarSlots.FromItems(places));
    }

    [Fact]
    public void Visible_ShowsAtMostNineSlots()
    {
        var slots = Enumerable.Range(0, 12).Select(i => (ushort)(i + 1)).ToList();
        var visible = ItemBarSlots.Visible(slots);
        Assert.Equal(PlaceableSlots.Count, visible.Count);
        Assert.Equal(slots.Take(9), visible);
    }

    [Fact]
    public void SelectedIndex_ReturnsSlotOfSelectedBlock()
    {
        ushort[] slots = { 10, 11, 12 };
        Assert.Equal(1, ItemBarSlots.SelectedIndex(slots, 11));
    }

    [Fact]
    public void FromItems_SkipsAir()
    {
        // 空気を置くアイテムは、設置の枠に入れない（#170 の潜在的な不具合）
        ushort?[] places = { PlaceableSlots.AirId, 10, PlaceableSlots.AirId, 11 };
        Assert.Equal(new ushort[] { 10, 11 }, ItemBarSlots.FromItems(places));
    }

    [Fact]
    public void SelectedIndex_BeyondBarSlots_IsNullSoNothingIsHighlighted()
    {
        // 10 件目以降を選んでいるときは、バーには無いので強調する枠は無い（一覧の中なので選択自体は有効）
        var slots = Enumerable.Range(10, 12).Select(i => (ushort)i).ToList();
        Assert.Null(ItemBarSlots.SelectedIndex(slots, 19));
        Assert.Equal(8, ItemBarSlots.SelectedIndex(slots, 18));
    }

    [Fact]
    public void SelectedIndex_NullWhenNothingSelectedOrNotInBar()
    {
        ushort[] slots = { 10, 11, 12 };
        Assert.Null(ItemBarSlots.SelectedIndex(slots, null));
        Assert.Null(ItemBarSlots.SelectedIndex(slots, 99));
        Assert.Null(ItemBarSlots.SelectedIndex(slots, PlaceableSlots.AirId));
    }
}
