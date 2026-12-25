using SandBox.Core;
using Xunit;

namespace Core.Tests;

public class EngineStateNameTests
{
    private static readonly Color32 Gray = new(128, 128, 128);

    // 扉: closed -(interact)-> opening -(timer 20)-> open
    private static BehaviorDefinition Door() => new(
        "test:door",
        "closed",
        new Dictionary<string, StateDefinition>
        {
            ["closed"] = new(null, null, new[] { new Transition(new PlayerInteractCondition(), "opening") }),
            ["opening"] = new("test:door_open", null, new[] { new Transition(new TimerCondition(20), "open") }),
            ["open"] = new(null, null, new[] { new Transition(new PlayerInteractCondition(), "closing") }),
            ["closing"] = new("test:door_close", null, new[] { new Transition(new TimerCondition(20), "closed") }),
        });

    private sealed class Rig
    {
        public World World { get; }
        public Chunk Chunk { get; }
        public ActiveBehaviorSet Active { get; } = new();
        public BehaviorEngine Engine { get; }
        private readonly Dictionary<ushort, BehaviorDefinition> _behaviors = new();

        public Rig(params BehaviorDefinition[] defs)
        {
            var registry = new BlockRegistry();
            World = new World(registry);
            Chunk = new Chunk(new ChunkPos(0, 0));
            World.AddChunk(Chunk);
            foreach (var def in defs)
            {
                var id = registry.Register(new BlockDefinition(def.Id + "_block", true, Gray, def.Id));
                _behaviors[id] = def;
            }
            Engine = new BehaviorEngine(World, _behaviors, Active, seed: 0);
        }

        public ushort IdOf(string behaviorId) => World.Registry.IdOf(behaviorId + "_block");

        public void Place(WorldPos pos, string behaviorId, BlockBehaviorState? state = null)
        {
            World.SetBlock(pos, IdOf(behaviorId));
            if (state is { } s) Chunk.SetBehaviorState(pos.LocalX, pos.Y, pos.LocalZ, s);
            Active.Add(pos);
        }
    }

    [Fact]
    public void CurrentStateName_ReturnsInitial_WhenNothingStored()
    {
        var rig = new Rig(Door());
        var pos = new WorldPos(4, 10, 4);
        rig.Place(pos, "test:door");
        Assert.Equal("closed", rig.Engine.CurrentStateName(pos));
    }

    [Fact]
    public void CurrentStateName_FollowsInteractAndTimer()
    {
        var rig = new Rig(Door());
        var pos = new WorldPos(4, 10, 4);
        rig.Place(pos, "test:door");

        rig.Engine.Interact(pos);
        rig.Engine.Tick();
        Assert.Equal("opening", rig.Engine.CurrentStateName(pos));

        for (int i = 0; i < 25; i++) rig.Engine.Tick();
        Assert.Equal("open", rig.Engine.CurrentStateName(pos));
    }

    [Fact]
    public void CurrentStateName_Null_ForNonBehaviorBlock()
    {
        var rig = new Rig(Door());
        var pos = new WorldPos(4, 10, 4);
        rig.World.SetBlock(pos, 0);
        Assert.Null(rig.Engine.CurrentStateName(pos));
    }

    [Fact]
    public void CurrentStateName_Null_ForUnloadedChunk()
    {
        var rig = new Rig(Door());
        Assert.Null(rig.Engine.CurrentStateName(new WorldPos(4000, 10, 4000)));
    }

    [Fact]
    public void CurrentStateName_Null_ForOutOfHeight()
    {
        var rig = new Rig(Door());
        Assert.Null(rig.Engine.CurrentStateName(new WorldPos(4, -1, 4)));
    }
}
