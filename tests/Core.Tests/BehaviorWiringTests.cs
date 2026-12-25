using SandBox.Core;
using Xunit;

namespace Core.Tests;

public class BehaviorWiringTests
{
    private static readonly Color32 Gray = new(128, 128, 128);

    private static BehaviorDefinition Door() => new(
        "test:door",
        "closed",
        new Dictionary<string, StateDefinition>
        {
            ["closed"] = new(null, null, new[] { new Transition(new PlayerInteractCondition(), "opening") }),
            ["opening"] = new("test:door_open", null, new[] { new Transition(new TimerCondition(20), "open") }),
            ["open"] = new(null, null, Array.Empty<Transition>()),
        });

    private static BehaviorDefinition Lamp() => new(
        "test:lamp",
        "off",
        new Dictionary<string, StateDefinition>
        {
            ["off"] = new(null, null, Array.Empty<Transition>()),
        });

    private sealed class Rig
    {
        public World World { get; }
        public Chunk Chunk { get; }
        public ActiveBehaviorSet Active { get; } = new();
        public BehaviorEngine Engine { get; }
        public TickScheduler Scheduler { get; }
        public ushort DoorId { get; }
        public ushort LampId { get; }
        public ushort StoneId { get; }

        public Rig()
        {
            var registry = new BlockRegistry();
            World = new World(registry);
            Chunk = new Chunk(new ChunkPos(0, 0));
            World.AddChunk(Chunk);
            DoorId = registry.Register(new BlockDefinition("test:door_block", true, Gray, "test:door"));
            LampId = registry.Register(new BlockDefinition("test:lamp_block", true, Gray, "test:lamp"));
            StoneId = registry.Register(new BlockDefinition("test:stone", true, Gray));
            var map = new Dictionary<ushort, BehaviorDefinition> { [DoorId] = Door(), [LampId] = Lamp() };
            World.BindBehaviors(map, Active);
            Engine = new BehaviorEngine(World, map, Active, seed: 0);
            Scheduler = new TickScheduler(World, registry, 20, 0, Engine);
        }

        public BlockBehaviorState? StateAt(WorldPos p) => Chunk.GetBehaviorState(p.LocalX, p.Y, p.LocalZ);
    }

    [Fact]
    public void PlacingDoorBlock_RegistersItInActiveSet()
    {
        var rig = new Rig();
        var pos = new WorldPos(3, 10, 3);
        rig.World.SetBlock(pos, rig.DoorId);
        Assert.Contains(pos, rig.Active.Positions);
        Assert.Equal("closed", rig.StateAt(pos)!.Value.CurrentState);

        rig.World.SetBlock(pos, 0);
        Assert.DoesNotContain(pos, rig.Active.Positions);
    }

    [Fact]
    public void Scheduler_AdvancesDoorThroughStates()
    {
        var rig = new Rig();
        var pos = new WorldPos(3, 10, 3);
        rig.World.SetBlock(pos, rig.DoorId);
        rig.Engine.Interact(pos);

        rig.Scheduler.Advance(1.0 / 20); // 1 ティック: closed -> opening
        Assert.Equal("opening", rig.StateAt(pos)!.Value.CurrentState);

        // 1 回の Advance は最大 10 ティックなので 2 回に分ける（誤差を避け少し多めに渡す）: opening -> open
        rig.Scheduler.Advance(0.51);
        rig.Scheduler.Advance(0.51);
        Assert.Equal("open", rig.StateAt(pos)!.Value.CurrentState);
    }

    [Fact]
    public void BreakingBlock_ClearsStateAndRemovesFromSet()
    {
        var rig = new Rig();
        var pos = new WorldPos(3, 10, 3);
        rig.World.SetBlock(pos, rig.DoorId);
        rig.Engine.Interact(pos);
        Assert.NotNull(rig.StateAt(pos));

        rig.World.SetBlock(pos, 0);
        Assert.Null(rig.StateAt(pos));
        Assert.DoesNotContain(pos, rig.Active.Positions);
    }

    [Fact]
    public void ReplacingWithAnotherBehaviorBlock_ReinitializesState()
    {
        var rig = new Rig();
        var pos = new WorldPos(3, 10, 3);
        rig.World.SetBlock(pos, rig.DoorId);
        rig.Engine.Interact(pos);
        rig.Scheduler.Advance(1.0 / 20);
        Assert.Equal("opening", rig.StateAt(pos)!.Value.CurrentState);

        rig.World.SetBlock(pos, rig.LampId);
        Assert.Equal(new BlockBehaviorState("off", 0, false, 0), rig.StateAt(pos)!.Value);
        Assert.Contains(pos, rig.Active.Positions);
    }

    [Fact]
    public void PlacingNonBehaviorBlock_RemovesFromSet()
    {
        var rig = new Rig();
        var pos = new WorldPos(3, 10, 3);
        rig.World.SetBlock(pos, rig.DoorId);
        rig.World.SetBlock(pos, rig.StoneId);
        Assert.DoesNotContain(pos, rig.Active.Positions);
        Assert.Null(rig.StateAt(pos));
    }

    [Fact]
    public void Interact_OnPositionNotInActiveSet_IsIgnored()
    {
        var rig = new Rig();
        var pos = new WorldPos(3, 10, 3);
        // セットを経由せずに動きを持つブロックを直接置く（登録されていない状態）
        rig.Chunk.Set(pos.LocalX, pos.Y, pos.LocalZ, rig.DoorId);
        rig.Engine.Interact(pos);
        Assert.Null(rig.StateAt(pos));
    }

    [Fact]
    public void PositionInUnloadedChunk_LeavesSetAfterOneTick()
    {
        var rig = new Rig();
        var pos = new WorldPos(3, 10, 3);
        rig.World.SetBlock(pos, rig.DoorId);
        rig.World.RemoveChunk(new ChunkPos(0, 0));

        rig.Engine.Tick();
        Assert.DoesNotContain(pos, rig.Active.Positions);
    }

    [Fact]
    public void AddChunk_WithDoorAndNoSavedState_RegistersAndInitializes()
    {
        var rig = new Rig();
        var chunk = new Chunk(new ChunkPos(1, 0));
        chunk.Set(2, 10, 3, rig.DoorId);
        rig.World.AddChunk(chunk);

        var pos = new WorldPos(16 + 2, 10, 3);
        Assert.Contains(pos, rig.Active.Positions);
        Assert.Equal(new BlockBehaviorState("closed", 0, false, 0), chunk.GetBehaviorState(2, 10, 3)!.Value);
    }

    [Fact]
    public void AddChunk_WithSavedState_KeepsIt()
    {
        var rig = new Rig();
        var chunk = new Chunk(new ChunkPos(1, 0));
        chunk.Set(2, 10, 3, rig.DoorId);
        chunk.SetBehaviorState(2, 10, 3, new BlockBehaviorState("opening", 7, false, 0));
        rig.World.AddChunk(chunk);

        Assert.Contains(new WorldPos(18, 10, 3), rig.Active.Positions);
        Assert.Equal(new BlockBehaviorState("opening", 7, false, 0), chunk.GetBehaviorState(2, 10, 3)!.Value);
    }

    [Fact]
    public void SavedDoor_AfterLoadAndAddChunk_StillAdvances()
    {
        var src = new Rig();
        var saved = new Chunk(new ChunkPos(1, 0));
        saved.Set(2, 10, 3, src.DoorId);
        saved.SetBehaviorState(2, 10, 3, new BlockBehaviorState("opening", 7, false, 0));
        var serializer = new ChunkSerializer();
        var bytes = serializer.Serialize(saved, src.World.Registry);

        var dst = new Rig();
        var loaded = serializer.Deserialize(bytes, new ChunkPos(1, 0), dst.World.Registry);
        Assert.False(loaded.Corrupt);
        dst.World.AddChunk(loaded.Chunk!);
        dst.Engine.Tick();

        var s = loaded.Chunk!.GetBehaviorState(2, 10, 3)!.Value;
        Assert.Equal("opening", s.CurrentState);
        Assert.Equal(8, s.TicksInState);
    }
}
