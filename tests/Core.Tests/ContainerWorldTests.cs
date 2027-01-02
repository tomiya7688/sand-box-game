using SandBox.Core;
using Xunit;

namespace Core.Tests;

/// <summary>容器（container）の行動定義の読み込み、World の保護（中身のある容器は壊せない・変えられない）、移動で中身が付いてくること（#69）。</summary>
public class ContainerWorldTests
{
    private static readonly Color32 Gray = new(128, 128, 128);

    private static string Chest(string extra = "") =>
        "{ \"id\": \"test:chest\", \"initial\": \"idle\", " + extra + " \"states\": { \"idle\": { \"transitions\": [] } } }";

    [Fact]
    public void ContainerKey_ParsesCapacity()
    {
        var def = BehaviorJson.Parse(Chest("\"container\": { \"capacity\": 27 },"), out var error);
        Assert.NotNull(def);
        Assert.Equal("", error);
        Assert.Equal(27, def!.ContainerCapacity);
    }

    [Fact]
    public void ContainerKey_Absent_IsNotAContainer()
    {
        var def = BehaviorJson.Parse(Chest(), out _);
        Assert.Null(def!.ContainerCapacity);
    }

    [Theory]
    [InlineData("\"container\": 5,")]
    [InlineData("\"container\": {},")]
    [InlineData("\"container\": { \"capacity\": 0 },")]
    [InlineData("\"container\": { \"capacity\": 10000 },")]
    [InlineData("\"container\": { \"capacity\": \"27\" },")]
    [InlineData("\"container\": { \"capacity\": 27, \"slots\": 3 },")]
    public void ContainerKey_RejectsBadValues(string extra)
    {
        Assert.Null(BehaviorJson.Parse(Chest(extra), out var error));
        Assert.False(string.IsNullOrEmpty(error));
    }

    private sealed class Rig
    {
        public World World { get; }
        public Chunk Chunk { get; }
        public BehaviorEngine Engine { get; }
        public ushort ChestId { get; }
        public ushort StoneId { get; }

        public Rig()
        {
            var registry = new BlockRegistry();
            World = new World(registry);
            Chunk = new Chunk(new ChunkPos(0, 0));
            World.AddChunk(Chunk);
            ChestId = registry.Register(new BlockDefinition("test:chest_block", true, Gray, "test:chest"));
            StoneId = registry.Register(new BlockDefinition("test:stone", true, Gray));
            var def = new BehaviorDefinition("test:chest", "idle",
                new Dictionary<string, StateDefinition> { ["idle"] = new(null, null, Array.Empty<Transition>()) })
            { ContainerCapacity = 4 };
            var map = new Dictionary<ushort, BehaviorDefinition> { [ChestId] = def };
            var active = new ActiveBehaviorSet();
            World.BindBehaviors(map, active);
            Engine = new BehaviorEngine(World, map, active, seed: 0);
        }
    }

    [Fact]
    public void Container_IsOperable_WithoutInteractFlag()
    {
        var rig = new Rig();
        var pos = new WorldPos(3, 10, 3);
        rig.World.SetBlock(pos, rig.ChestId);
        Assert.True(rig.Engine.AcceptsInteract(rig.ChestId));
        Assert.Equal(4, rig.World.ContainerCapacityAt(pos));
        Assert.Null(rig.World.ContainerCapacityAt(new WorldPos(5, 10, 5)));
    }

    [Fact]
    public void NonEmptyContainer_CannotBeBrokenOrReplaced()
    {
        var rig = new Rig();
        var pos = new WorldPos(3, 10, 3);
        rig.World.SetBlock(pos, rig.ChestId);
        rig.World.Containers.TryDeposit(pos, "base:a", 2, 4);

        rig.World.SetBlock(pos, 0);
        Assert.Equal(rig.ChestId, rig.World.GetBlock(pos));
        rig.World.SetBlock(pos, rig.StoneId);
        Assert.Equal(rig.ChestId, rig.World.GetBlock(pos));
        Assert.Equal(2, rig.World.Containers.Total(pos));
    }

    [Fact]
    public void EmptyContainer_CanBeBroken()
    {
        var rig = new Rig();
        var pos = new WorldPos(3, 10, 3);
        rig.World.SetBlock(pos, rig.ChestId);
        rig.World.SetBlock(pos, 0);
        Assert.Equal(0, rig.World.GetBlock(pos));
    }

    [Fact]
    public void SameIdWrite_DoesNotTouchContents()
    {
        var rig = new Rig();
        var pos = new WorldPos(3, 10, 3);
        rig.World.SetBlock(pos, rig.ChestId);
        rig.World.Containers.TryDeposit(pos, "base:a", 1, 4);
        rig.World.SetBlock(pos, rig.ChestId);
        Assert.Equal(1, rig.World.Containers.Total(pos));
    }

    [Fact]
    public void PlacingOverOrphanContents_ClearsThemForTheNewBlock()
    {
        var rig = new Rig();
        var pos = new WorldPos(3, 10, 3);
        rig.World.Containers.TryDeposit(pos, "base:old", 3, 4);
        rig.World.SetBlock(pos, rig.ChestId);
        Assert.True(rig.World.Containers.IsEmpty(pos));
    }

    [Fact]
    public void Undo_OfPlacingAChestWithContents_IsBlocked_AndKeepsTheChest()
    {
        var rig = new Rig();
        rig.World.Journal = new UndoJournal();
        var pos = new WorldPos(3, 10, 3);
        rig.World.Journal.RunUnit(rig.World, "チェストを置く", () => { rig.World.SetBlock(pos, rig.ChestId); return 0; }, out _);
        rig.World.Containers.TryDeposit(pos, "base:a", 1, 4);

        var outcome = rig.World.Journal.Undo(rig.World);

        Assert.Equal(UndoStatus.Blocked, outcome.Status);
        Assert.Equal(rig.ChestId, rig.World.GetBlock(pos));
        Assert.Equal(1, rig.World.Containers.Total(pos));
    }

    [Fact]
    public void MoveBlocks_CarriesContents_WithTheContainer()
    {
        var rig = new Rig();
        var from = new WorldPos(3, 10, 3);
        var to = new WorldPos(4, 10, 3);
        rig.World.SetBlock(from, rig.ChestId);
        rig.World.Containers.TryDeposit(from, "base:a", 2, 4);

        rig.World.MoveBlocks(new[] { (from, to) });

        Assert.Equal(rig.ChestId, rig.World.GetBlock(to));
        Assert.Equal(2, rig.World.Containers.Total(to));
        Assert.True(rig.World.Containers.IsEmpty(from));
    }
}
