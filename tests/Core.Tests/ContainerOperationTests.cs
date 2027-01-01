using SandBox.Core;
using Xunit;

namespace Core.Tests;

/// <summary>右クリックの出し入れ（ContainerOperation）と、画面の一行（Describe）（#69）。</summary>
public class ContainerOperationTests
{
    private static readonly WorldPos Pos = new(0, 3, 0);

    [Fact]
    public void Deposit_MovesOneHeldItem_FromActorToContainer()
    {
        var store = new ContainerStore();
        var actor = new PlayerState(new WorldPos(0, 0, 0), new Dictionary<string, int> { ["base:stone_item"] = 2 });

        var r = ContainerOperation.Interact(store, Pos, 10, actor, "base:stone_item");

        Assert.True(r.Changed);
        Assert.Equal(1, actor.Count("base:stone_item"));
        Assert.Equal(1, store.Contents(Pos)["base:stone_item"]);
        Assert.Contains("1/10", r.Message);
    }

    [Fact]
    public void Withdraw_WhenHoldingNothingOfThatKind_TakesOneOfFirstKind_InNameOrder()
    {
        var store = new ContainerStore();
        store.TryDeposit(Pos, "base:stone_item", 1, 10);
        store.TryDeposit(Pos, "base:dirt_item", 2, 10);
        var actor = new PlayerState(new WorldPos(0, 0, 0));

        var r = ContainerOperation.Interact(store, Pos, 10, actor, heldItem: null);

        Assert.True(r.Changed);
        Assert.Equal(1, actor.Count("base:dirt_item"));
        Assert.Equal(1, store.Contents(Pos)["base:dirt_item"]);
        Assert.Equal(1, store.Contents(Pos)["base:stone_item"]);
    }

    [Fact]
    public void Deposit_WhenFull_ChangesNothing()
    {
        var store = new ContainerStore();
        store.TryDeposit(Pos, "base:a", 2, 2);
        var actor = new PlayerState(new WorldPos(0, 0, 0), new Dictionary<string, int> { ["base:b"] = 1 });

        var r = ContainerOperation.Interact(store, Pos, 2, actor, "base:b");

        Assert.False(r.Changed);
        Assert.Contains("満杯", r.Message);
        Assert.Equal(1, actor.Count("base:b"));
        Assert.Equal(2, store.Total(Pos));
    }

    [Fact]
    public void Withdraw_FromEmpty_SaysEmpty_AndChangesNothing()
    {
        var store = new ContainerStore();
        var actor = new PlayerState(new WorldPos(0, 0, 0));

        var r = ContainerOperation.Interact(store, Pos, 10, actor, null);

        Assert.False(r.Changed);
        Assert.Equal("チェストは空です", r.Message);
        Assert.Empty(actor.Inventory);
    }

    [Fact]
    public void Describe_ShowsTotalCapacityAndSortedContents()
    {
        var store = new ContainerStore();
        store.TryDeposit(Pos, "base:b", 2, 10);
        store.TryDeposit(Pos, "base:a", 1, 10);

        var line = ContainerOperation.Describe(store, Pos, 10);

        Assert.StartsWith("チェスト 3/10: base:a × 1、base:b × 2", line);
    }

    [Fact]
    public void Describe_EmptyChest_SaysEmpty()
    {
        Assert.StartsWith("チェスト 0/10（空）", ContainerOperation.Describe(new ContainerStore(), Pos, 10));
    }
}
