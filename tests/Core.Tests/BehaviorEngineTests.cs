using SandBox.Core;
using Xunit;

namespace Core.Tests;

public class BehaviorEngineTests
{
    private static readonly Color32 Gray = new(128, 128, 128);

    // 扉: closed -(interact)-> opening -(timer 20)-> open -(interact)-> closing -(timer 20)-> closed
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

    /// <summary>チャンク (0,0) を読み込んだワールドに、1 種類の動きを持つブロックを登録して組み立てる。</summary>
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

        public BlockBehaviorState StateAt(WorldPos pos)
        {
            var s = Chunk.GetBehaviorState(pos.LocalX, pos.Y, pos.LocalZ);
            Assert.NotNull(s);
            return s!.Value;
        }
    }

    [Fact]
    public void TimerTransition_FiresAfterTicks_OnceEachTick()
    {
        var rig = new Rig(Door());
        var pos = new WorldPos(4, 10, 4);
        rig.Place(pos, "test:door", new BlockBehaviorState("opening", 0, false, 0));

        for (int i = 0; i < 19; i++) rig.Engine.Tick();
        Assert.Equal("opening", rig.StateAt(pos).CurrentState);
        Assert.Equal(19, rig.StateAt(pos).TicksInState);

        rig.Engine.Tick();
        Assert.Equal("open", rig.StateAt(pos).CurrentState);
        Assert.Equal(0, rig.StateAt(pos).TicksInState);
    }

    [Fact]
    public void InteractTransition_FiresOnlyOnNextTick()
    {
        var rig = new Rig(Door());
        var pos = new WorldPos(4, 10, 4);
        rig.Place(pos, "test:door", new BlockBehaviorState("closed", 0, false, 0));

        // Interact なしの Tick では遷移しない
        rig.Engine.Tick();
        Assert.Equal("closed", rig.StateAt(pos).CurrentState);

        // Interact した時点ではまだ遷移しない（フラグが立つだけ）
        rig.Engine.Interact(pos);
        Assert.Equal("closed", rig.StateAt(pos).CurrentState);
        Assert.True(rig.StateAt(pos).InteractPending);

        rig.Engine.Tick();
        Assert.Equal("opening", rig.StateAt(pos).CurrentState);
        Assert.False(rig.StateAt(pos).InteractPending);

        // フラグは消えているので、次の Tick でも "opening" のまま
        rig.Engine.Tick();
        Assert.Equal("opening", rig.StateAt(pos).CurrentState);
        Assert.Equal(1, rig.StateAt(pos).TicksInState);
    }

    [Fact]
    public void TwoTransitionsSatisfied_OnlyFirstFiresInOneTick()
    {
        // "a" は timer 1 で "b"、interact で "c"。"b" は timer 1 で "d"（連鎖しないことの確認）
        var def = new BehaviorDefinition("test:multi", "a", new Dictionary<string, StateDefinition>
        {
            ["a"] = new(null, null, new[]
            {
                new Transition(new TimerCondition(1), "b"),
                new Transition(new PlayerInteractCondition(), "c"),
            }),
            ["b"] = new(null, null, new[] { new Transition(new TimerCondition(1), "d") }),
            ["c"] = new(null, null, Array.Empty<Transition>()),
            ["d"] = new(null, null, Array.Empty<Transition>()),
        });
        var rig = new Rig(def);
        var pos = new WorldPos(4, 10, 4);
        rig.Place(pos, "test:multi", new BlockBehaviorState("a", 0, false, 0));

        rig.Engine.Interact(pos);
        rig.Engine.Tick();

        Assert.Equal("b", rig.StateAt(pos).CurrentState);
        Assert.Equal(0, rig.StateAt(pos).TicksInState);
        Assert.False(rig.StateAt(pos).InteractPending);
    }

    [Fact]
    public void SignalFromAnyOfSixNeighbors_IsReceived()
    {
        var world = new World(new BlockRegistry());
        world.AddChunk(new Chunk(new ChunkPos(0, 0)));
        var center = new WorldPos(5, 10, 5);
        var neighbors = new[]
        {
            new WorldPos(6, 10, 5), new WorldPos(4, 10, 5),
            new WorldPos(5, 11, 5), new WorldPos(5, 9, 5),
            new WorldPos(5, 10, 6), new WorldPos(5, 10, 4),
        };

        foreach (var n in neighbors)
        {
            var source = n;
            Assert.Equal(5, SignalCalculator.ReceivedAt(world, center, p => p == source ? 5 : 0));
        }

        // 自分自身の出力は含まれない
        Assert.Equal(0, SignalCalculator.ReceivedAt(world, center, p => p == center ? 15 : 0));
    }

    [Fact]
    public void SignalReceived_IsMaximumOfNeighbors()
    {
        var world = new World(new BlockRegistry());
        world.AddChunk(new Chunk(new ChunkPos(0, 0)));
        var center = new WorldPos(5, 10, 5);
        int Emit(WorldPos p) => p == new WorldPos(6, 10, 5) ? 3 : p == new WorldPos(5, 9, 5) ? 12 : 0;

        Assert.Equal(12, SignalCalculator.ReceivedAt(world, center, Emit));
    }

    [Fact]
    public void SignalFromUnloadedChunkNeighbor_CountsAsZero()
    {
        var world = new World(new BlockRegistry());
        world.AddChunk(new Chunk(new ChunkPos(0, 0)));
        var center = new WorldPos(0, 10, 5);
        var unloaded = new WorldPos(-1, 10, 5);

        Assert.Equal(0, SignalCalculator.ReceivedAt(world, center, p => p == unloaded ? 7 : 0));
    }

    [Fact]
    public void SignalOutput_ReachesNeighborOnNextTick()
    {
        // 送信側: interact で "on"（Signal 15）。受信側: signal_at_least 10 で "lit"
        var lever = new BehaviorDefinition("test:lever", "off", new Dictionary<string, StateDefinition>
        {
            ["off"] = new(null, null, new[] { new Transition(new PlayerInteractCondition(), "on") }),
            ["on"] = new(null, 15, Array.Empty<Transition>()),
        });
        var lamp = new BehaviorDefinition("test:lamp", "dark", new Dictionary<string, StateDefinition>
        {
            ["dark"] = new(null, null, new[] { new Transition(new SignalAtLeastCondition(10), "lit") }),
            ["lit"] = new(null, null, Array.Empty<Transition>()),
        });
        var rig = new Rig(lever, lamp);
        var leverPos = new WorldPos(4, 10, 4);
        var lampPos = new WorldPos(5, 10, 4);
        rig.Place(leverPos, "test:lever", new BlockBehaviorState("off", 0, false, 0));
        rig.Place(lampPos, "test:lamp", new BlockBehaviorState("dark", 0, false, 0));

        rig.Engine.Interact(leverPos);
        rig.Engine.Tick();
        Assert.Equal("on", rig.StateAt(leverPos).CurrentState);
        Assert.Equal("dark", rig.StateAt(lampPos).CurrentState);
        Assert.Equal(0, rig.StateAt(lampPos).ReceivedSignal);

        rig.Engine.Tick();
        Assert.Equal(15, rig.StateAt(lampPos).ReceivedSignal);
        Assert.Equal("lit", rig.StateAt(lampPos).CurrentState);
    }

    [Fact]
    public void Transition_MarksChunkSaveDirty_IdleTickDoesNot()
    {
        var rig = new Rig(Door());
        var pos = new WorldPos(4, 10, 4);
        rig.Place(pos, "test:door", new BlockBehaviorState("closed", 0, false, 0));

        // "closed" はタイマーを持たないので、何も起きないティックは状態を変えない
        rig.Chunk.SaveDirty = false;
        rig.Engine.Tick();
        Assert.False(rig.Chunk.SaveDirty);
        Assert.Equal(new BlockBehaviorState("closed", 0, false, 0), rig.StateAt(pos));

        // Interact のフラグを立てるだけでも保存対象になる
        rig.Engine.Interact(pos);
        Assert.True(rig.Chunk.SaveDirty);

        // 遷移は保存対象になる
        rig.Chunk.SaveDirty = false;
        rig.Engine.Tick();
        Assert.True(rig.Chunk.SaveDirty);
        Assert.Equal("opening", rig.StateAt(pos).CurrentState);

        // タイマーの進行（TicksInState の変化）も保存対象になる
        rig.Chunk.SaveDirty = false;
        rig.Engine.Tick();
        Assert.True(rig.Chunk.SaveDirty);
        Assert.Equal(1, rig.StateAt(pos).TicksInState);
    }

    [Fact]
    public void BlockWithoutStoredState_StartsInInitialState()
    {
        var rig = new Rig(Door());
        var pos = new WorldPos(4, 10, 4);
        rig.Place(pos, "test:door");

        rig.Engine.Interact(pos);
        rig.Engine.Tick();

        Assert.Equal("opening", rig.StateAt(pos).CurrentState);
    }

    [Fact]
    public void PositionWithoutBehaviorBlock_IsRemovedFromActiveSet()
    {
        var rig = new Rig(Door());
        var pos = new WorldPos(4, 10, 4);
        rig.Place(pos, "test:door", new BlockBehaviorState("closed", 0, false, 0));
        rig.World.SetBlock(pos, 0);

        rig.Engine.Tick();

        Assert.Empty(rig.Active.Positions);
    }

    [Fact]
    public void ActiveBehaviorSet_AddAndRemove()
    {
        var set = new ActiveBehaviorSet();
        var a = new WorldPos(1, 2, 3);
        var b = new WorldPos(-4, 5, 6);
        set.Add(a);
        set.Add(a);
        set.Add(b);
        Assert.Equal(2, set.Positions.Count);
        set.Remove(a);
        Assert.Equal(new[] { b }, set.Positions);
    }

    [Theory]
    [InlineData(16)]
    [InlineData(-1)]
    public void StateSignalOutOfRange_Throws(int signal)
    {
        var def = new BehaviorDefinition("test:bad", "s", new Dictionary<string, StateDefinition>
        {
            ["s"] = new(null, signal, Array.Empty<Transition>()),
        });
        var world = new World(new BlockRegistry());
        var map = new Dictionary<ushort, BehaviorDefinition> { [1] = def };

        Assert.Throws<ArgumentOutOfRangeException>(() => new BehaviorEngine(world, map, new ActiveBehaviorSet(), seed: 0));
    }

    [Theory]
    [InlineData(16)]
    [InlineData(-1)]
    public void SignalAtLeastLevelOutOfRange_Throws(int level)
    {
        var def = new BehaviorDefinition("test:bad", "s", new Dictionary<string, StateDefinition>
        {
            ["s"] = new(null, null, new[]
            {
                new Transition(new AnyCondition(new Condition[] { new SignalAtLeastCondition(level) }), "s"),
            }),
        });
        var world = new World(new BlockRegistry());
        var map = new Dictionary<ushort, BehaviorDefinition> { [1] = def };

        Assert.Throws<ArgumentOutOfRangeException>(() => new BehaviorEngine(world, map, new ActiveBehaviorSet(), seed: 0));
    }
}
