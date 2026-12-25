using SandBox.Core;
using Xunit;

namespace Core.Tests;

public class AnimationPlaybackTests
{
    private static readonly Color32 Gray = new(128, 128, 128);

    // 扉: closed -(interact)-> opening（animation, timer 20）-> open（animation なし）
    private static BehaviorDefinition Door() => new(
        "test:door",
        "closed",
        new Dictionary<string, StateDefinition>
        {
            ["closed"] = new(null, null, new[] { new Transition(new PlayerInteractCondition(), "opening") }),
            ["opening"] = new("test:open", null, new[] { new Transition(new TimerCondition(20), "open") }),
            ["open"] = new(null, null, Array.Empty<Transition>()),
        });

    private sealed class Rig
    {
        public World World { get; }
        public Chunk Chunk { get; }
        public ActiveBehaviorSet Active { get; } = new();
        public BehaviorEngine Engine { get; }

        public Rig()
        {
            var registry = new BlockRegistry();
            World = new World(registry);
            Chunk = new Chunk(new ChunkPos(0, 0));
            World.AddChunk(Chunk);
            var id = registry.Register(new BlockDefinition("test:door_block", true, Gray, "test:door"));
            Engine = new BehaviorEngine(World, new Dictionary<ushort, BehaviorDefinition> { [id] = Door() }, Active, seed: 0);
            DoorId = id;
        }

        public ushort DoorId { get; }

        public void Place(WorldPos pos, BlockBehaviorState? state = null)
        {
            World.SetBlock(pos, DoorId);
            if (state is { } s) Chunk.SetBehaviorState(pos.LocalX, pos.Y, pos.LocalZ, s);
            Active.Add(pos);
        }
    }

    private static readonly WorldPos P = new(4, 10, 4);

    [Fact]
    public void CurrentPlayback_StartsAtZeroOnEntry()
    {
        var rig = new Rig();
        rig.Place(P);
        rig.Engine.Interact(P);
        rig.Engine.Tick();
        Assert.Equal(new AnimationPlayback("test:open", 0f), rig.Engine.CurrentPlayback(P));
    }

    [Fact]
    public void CurrentPlayback_FollowsTicksInState()
    {
        var rig = new Rig();
        rig.Place(P);
        rig.Engine.Interact(P);
        rig.Engine.Tick();
        for (int i = 0; i < 10; i++) rig.Engine.Tick();
        Assert.Equal(0.5f, rig.Engine.CurrentPlayback(P)!.Value.StartSeconds);
        for (int i = 0; i < 9; i++) rig.Engine.Tick();
        Assert.Equal(0.95f, rig.Engine.CurrentPlayback(P)!.Value.StartSeconds);
        rig.Engine.Tick();
        Assert.Null(rig.Engine.CurrentPlayback(P));
    }

    [Fact]
    public void CurrentPlayback_Restored_FromSavedTicks()
    {
        var rig = new Rig();
        rig.Place(P, new BlockBehaviorState("opening", 7, false, 0));
        Assert.Equal(new AnimationPlayback("test:open", 0.35f), rig.Engine.CurrentPlayback(P));
    }

    [Fact]
    public void CurrentPlayback_NullWhenNotLoadedOrNoBehavior()
    {
        var rig = new Rig();
        Assert.Null(rig.Engine.CurrentPlayback(new WorldPos(500, 10, 500)));
        Assert.Null(rig.Engine.CurrentPlayback(P)); // 空気
    }

    [Fact]
    public void TicksPerSecond_Is20() => Assert.Equal(20, BehaviorEngine.TicksPerSecond);
}
