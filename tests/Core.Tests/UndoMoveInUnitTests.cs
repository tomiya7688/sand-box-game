using SandBox.Core;
using Xunit;

namespace Core.Tests;

// 単位の中の移動（MoveBlocks）の取り消し。Issue #196（移動と置き換えの組み合わせ）、#250（移動だけの単位も上限に数える）、
// #369（上限超過の巻き戻しで移動も戻る）、
// #103（動き続けても移動の記録が増え続けない）。
public class UndoMoveInUnitTests
{
    private static readonly WorldPos A = new(1, 10, 1);
    private static readonly WorldPos B = new(2, 10, 1);

    private static (World world, ushort stone, UndoJournal journal) Make(int maxUnits = UndoJournal.MaxUnits, int maxCells = UndoJournal.MaxCells)
    {
        var reg = new BlockRegistry();
        var stone = reg.Register(new BlockDefinition("base:stone", true, default));
        var world = new World(reg);
        world.AddChunk(new Chunk(new ChunkPos(0, 0)));
        var journal = new UndoJournal(maxUnits, maxCells);
        world.Journal = journal;
        return (world, stone, journal);
    }

    private static void Move(World world, WorldPos from, WorldPos to) =>
        world.MoveBlocks(new List<(WorldPos From, WorldPos To)> { (from, to) });

    [Fact]
    public void Undo_MoveThenClearDestination_ReturnsBlockToSource()
    {
        var (world, stone, journal) = Make();
        world.SetBlock(A, stone);

        journal.BeginUnit("移動して消す");
        Move(world, A, B);
        world.SetBlock(B, 0);
        journal.EndUnit();

        Assert.Equal(UndoStatus.Undone, journal.Undo(world).Status);
        Assert.Equal(stone, world.GetBlock(A));
        Assert.Equal(0, world.GetBlock(B));
    }

    [Fact]
    public void Undo_PlaceThenMove_LeavesNeitherCell()
    {
        var (world, stone, journal) = Make();

        journal.BeginUnit("置いて移動");
        world.SetBlock(A, stone);
        Move(world, A, B);
        journal.EndUnit();

        Assert.Equal(UndoStatus.Undone, journal.Undo(world).Status);
        Assert.Equal(0, world.GetBlock(A));
        Assert.Equal(0, world.GetBlock(B));
    }

    [Fact]
    public void MoveOnlyUnits_CountTowardCellLimit()
    {
        var (world, stone, journal) = Make(maxCells: 10);
        world.SetBlock(A, stone);

        for (int i = 0; i < 50; i++)
            journal.RunUnit("移動だけ", () => Move(world, i % 2 == 0 ? A : B, i % 2 == 0 ? B : A));

        Assert.Equal(5, journal.UnitCount);
        Assert.Equal(10, journal.TotalCells);
    }

    [Fact]
    public void EndlessMoves_DoNotGrowMovedRecords()
    {
        var (world, stone, journal) = Make();
        journal.RunUnit(world, "設置", () => world.SetBlock(A, stone));

        // 履歴の単位が残ったまま、単位の外で動き続ける（ピストンと同じ）。覚える座標は単位が変えたセルだけ。
        var at = A;
        for (int i = 0; i < 200; i++)
        {
            var next = new WorldPos(1 + (i + 1) % 14, 10, 1);
            Move(world, at, next);
            at = next;
        }

        var field = typeof(UndoJournal).GetField("_movedAt", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance)!;
        Assert.Single((System.Collections.IDictionary)field.GetValue(journal)!);
    }

    [Fact]
    public void RollBack_OverCellLimit_RestoresMovedBlocks()
    {
        var (world, stone, journal) = Make(maxCells: 1);
        world.SetBlock(A, stone);

        var result = journal.RunUnit(world, "移動", () => Move(world, A, B));

        Assert.Equal(UndoEndResult.Rejected, result);
        Assert.Equal(stone, world.GetBlock(A));
        Assert.Equal(0, world.GetBlock(B));
    }

    [Fact]
    public void RollBack_OverCellLimit_ReturnsMovedContainerWithContents()
    {
        var reg = new BlockRegistry();
        var chest = reg.Register(new BlockDefinition("test:chest", true, default, "test:box"));
        var world = new World(reg);
        var box = new BehaviorDefinition("test:box", "a",
            new Dictionary<string, StateDefinition> { ["a"] = new(null, null, Array.Empty<Transition>()) })
        {
            ContainerCapacity = 10,
        };
        world.BindBehaviors(new Dictionary<ushort, BehaviorDefinition> { [chest] = box }, new ActiveBehaviorSet());
        world.AddChunk(new Chunk(new ChunkPos(0, 0)));
        var journal = new UndoJournal(maxCells: 1);
        world.Journal = journal;
        world.SetBlock(A, chest);
        Assert.True(world.Containers.TryDeposit(A, "test:gem", 3, 10));
        var c = new WorldPos(3, 10, 1);

        var result = journal.RunUnit(world, "容器を 2 回移動", () => { Move(world, A, B); Move(world, B, c); });

        Assert.Equal(UndoEndResult.Rejected, result);
        Assert.Equal(chest, world.GetBlock(A));
        Assert.Equal(0, world.GetBlock(B));
        Assert.Equal(0, world.GetBlock(c));
        Assert.Equal(3, world.Containers.Total(A));
        Assert.True(world.Containers.IsEmpty(c));
    }
}
