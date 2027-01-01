using SandBox.Core;
using Xunit;

namespace Core.Tests;

/// <summary>容器の中身（ContainerStore）の出し入れ・移動・容量の規則（#69）。</summary>
public class ContainerStoreTests
{
    private static readonly WorldPos Pos = new(1, 5, 1);

    [Fact]
    public void Deposit_AddsCount_AndMarksDirty()
    {
        var store = new ContainerStore();
        Assert.True(store.TryDeposit(Pos, "base:stone_item", 3, capacity: 10));
        Assert.Equal(3, store.Contents(Pos)["base:stone_item"]);
        Assert.Equal(3, store.Total(Pos));
        Assert.True(store.IsDirty);
    }

    [Fact]
    public void Deposit_RefusesWhenTotalWouldExceedCapacity_AndChangesNothing()
    {
        var store = new ContainerStore();
        Assert.True(store.TryDeposit(Pos, "a:x", 4, capacity: 5));
        Assert.False(store.TryDeposit(Pos, "a:y", 2, capacity: 5));
        Assert.Equal(4, store.Total(Pos));
        Assert.False(store.Contents(Pos).ContainsKey("a:y"));
    }

    [Fact]
    public void Deposit_RefusesZeroOrNegativeCount()
    {
        var store = new ContainerStore();
        Assert.False(store.TryDeposit(Pos, "a:x", 0, capacity: 5));
        Assert.False(store.TryDeposit(Pos, "a:x", -1, capacity: 5));
        Assert.True(store.IsEmpty(Pos));
    }

    [Fact]
    public void Deposit_RefusesPerItemOverLimit()
    {
        var store = new ContainerStore();
        Assert.True(store.TryDeposit(Pos, "a:x", EffectLimits.MaxItemCount, capacity: int.MaxValue));
        Assert.False(store.TryDeposit(Pos, "a:x", 1, capacity: int.MaxValue));
    }

    [Fact]
    public void Withdraw_RemovesCount_AndDropsEmptyEntries()
    {
        var store = new ContainerStore();
        store.TryDeposit(Pos, "a:x", 2, capacity: 10);
        Assert.True(store.TryWithdraw(Pos, "a:x", 2));
        Assert.True(store.IsEmpty(Pos));
        Assert.Equal(0, store.NonEmptyCount);
    }

    [Fact]
    public void Withdraw_RefusesWhenNotEnough_AndChangesNothing()
    {
        var store = new ContainerStore();
        store.TryDeposit(Pos, "a:x", 1, capacity: 10);
        store.MarkSaved();
        Assert.False(store.TryWithdraw(Pos, "a:x", 2));
        Assert.False(store.TryWithdraw(Pos, "a:none", 1));
        Assert.Equal(1, store.Total(Pos));
        Assert.False(store.IsDirty);
    }

    [Fact]
    public void Clear_RemovesAllContents()
    {
        var store = new ContainerStore();
        store.TryDeposit(Pos, "a:x", 2, capacity: 10);
        store.Clear(Pos);
        Assert.True(store.IsEmpty(Pos));
    }

    [Fact]
    public void Move_CarriesContents_ToNewPosition()
    {
        var store = new ContainerStore();
        var to = new WorldPos(2, 5, 1);
        store.TryDeposit(Pos, "a:x", 3, capacity: 10);
        store.Move(Pos, to);
        Assert.True(store.IsEmpty(Pos));
        Assert.Equal(3, store.Total(to));
    }

    [Fact]
    public void Move_OverOrphanContents_RemovesThem_WhenSourceHasNone()
    {
        var store = new ContainerStore();
        var to = new WorldPos(2, 5, 1);
        store.TryDeposit(to, "a:old", 1, capacity: 10);
        store.Move(Pos, to);
        Assert.True(store.IsEmpty(to));
    }

    [Fact]
    public void Contents_IsReadOnlyView_ForEmptyPosition()
    {
        var store = new ContainerStore();
        Assert.Empty(store.Contents(Pos));
        Assert.Equal(0, store.Total(Pos));
    }
}
