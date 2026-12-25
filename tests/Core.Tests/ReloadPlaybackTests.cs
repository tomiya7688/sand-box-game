using SandBox.Core;
using Xunit;

namespace Core.Tests;

public class ReloadPlaybackTests
{
    private static readonly Color32 Gray = new(128, 128, 128);

    // 扉: closed -(interact)-> opening -(timer 20)-> open（open は保持用アニメーション）
    private static BehaviorDefinition Door() => new(
        "test:door",
        "closed",
        new Dictionary<string, StateDefinition>
        {
            ["closed"] = new(null, null, new[] { new Transition(new PlayerInteractCondition(), "opening") }),
            ["opening"] = new("test:door_open", null, new[] { new Transition(new TimerCondition(20), "open") }),
            ["open"] = new("test:door_held", null, new[] { new Transition(new PlayerInteractCondition(), "closing") }),
            ["closing"] = new("test:door_close", null, new[] { new Transition(new TimerCondition(20), "closed") }),
        });

    private static (World World, Chunk Chunk, ActiveBehaviorSet Active, BehaviorEngine Engine) Build(BlockRegistry registry, Chunk chunk)
    {
        var world = new World(registry);
        world.AddChunk(chunk);
        var def = Door();
        var behaviors = new Dictionary<ushort, BehaviorDefinition>
        {
            [registry.IdOf("test:door_block")] = def,
        };
        var active = new ActiveBehaviorSet();
        return (world, chunk, active, new BehaviorEngine(world, behaviors, active, seed: 0));
    }

    [Fact]
    public void DoorSavedInOpenState_ReloadsWithHeldPlayback()
    {
        var registry = new BlockRegistry();
        registry.Register(new BlockDefinition("test:door_block", true, Gray, "test:door"));
        var pos = new WorldPos(4, 10, 4);

        var (world, chunk, active, engine) = Build(registry, new Chunk(new ChunkPos(0, 0)));
        world.SetBlock(pos, registry.IdOf("test:door_block"));
        active.Add(pos);

        engine.Interact(pos);
        engine.Tick();
        for (int i = 0; i < 25; i++) engine.Tick();
        Assert.Equal("open", engine.CurrentStateName(pos));

        var ser = new ChunkSerializer();
        var bytes = ser.Serialize(chunk, registry);

        var loaded = ser.Deserialize(bytes, new ChunkPos(0, 0), registry);
        Assert.False(loaded.Corrupt);
        var (_, _, _, engine2) = Build(registry, loaded.Chunk!);

        Assert.Equal("open", engine2.CurrentStateName(pos));
        var playback = engine2.CurrentPlayback(pos);
        Assert.NotNull(playback);
        Assert.Equal("test:door_held", playback!.Value.AnimationId);
        Assert.Equal("test:door_held", engine2.CurrentAnimationId(pos));
        Assert.True(playback.Value.StartSeconds >= 0f);
    }
}
