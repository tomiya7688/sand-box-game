using SandBox.Core;
using Xunit;

namespace Core.Tests;

// Issue #168: Ctrl+Z でピストンの動作の状態が初期状態に戻らないことを、実データのピストンで確かめる。
public class UndoPistonStateTests
{
    private static readonly WorldPos PistonPos = new(8, 9, 8);

    private sealed record Setup(World World, Chunk Chunk, BehaviorEngine Engine, UndoJournal Journal, ushort Piston, ushort Stone);

    private static string RealModsRoot()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null && !File.Exists(Path.Combine(dir.FullName, "project.godot"))) dir = dir.Parent;
        Assert.NotNull(dir);
        return Path.Combine(dir!.FullName, "mods");
    }

    // 信号を受け続けるピストンを置き、伸びきる（または途中の）状態まで進める。
    private static Setup Build(string untilState)
    {
        var blocks = new BlockRegistry();
        var behaviors = new BehaviorRegistry();
        new ModLoader(blocks, new ItemRegistry(), new LoadReport(), behaviors, new AnimationRegistry()).LoadMods(RealModsRoot());
        Assert.True(behaviors.TryGet("base:piston", out var piston));

        var registry = new BlockRegistry();
        var pistonId = registry.Register(new BlockDefinition("base:piston", false, default, "base:piston"));
        registry.Register(new BlockDefinition("base:piston_head", false, default));
        var stoneId = registry.Register(new BlockDefinition("base:stone", true, default));
        var lampId = registry.Register(new BlockDefinition("test:lamp", true, default, "test:lamp"));
        var lamp = new BehaviorDefinition("test:lamp", "on", new Dictionary<string, StateDefinition>
        {
            ["on"] = new StateDefinition(null, 1, Array.Empty<Transition>()),
        });

        var world = new World(registry);
        var chunk = new Chunk(new ChunkPos(0, 0));
        world.AddChunk(chunk);
        var active = new ActiveBehaviorSet();
        var engine = new BehaviorEngine(world, new Dictionary<ushort, BehaviorDefinition>
        {
            [pistonId] = piston,
            [lampId] = lamp,
        }, active, seed: 0);
        var journal = new UndoJournal();
        world.Journal = journal;

        world.SetBlock(PistonPos, pistonId);
        world.SetBlock(new WorldPos(8, 9, 9), lampId); // 信号源は後ろ
        active.Add(PistonPos);
        active.Add(new WorldPos(8, 9, 9));
        for (int t = 0; t < 20 && engine.CurrentStateName(PistonPos) != untilState; t++) engine.Tick();
        Assert.Equal(untilState, engine.CurrentStateName(PistonPos));
        return new Setup(world, chunk, engine, journal, pistonId, stoneId);
    }

    private static BlockBehaviorState? StateOf(Setup s) => s.Chunk.GetBehaviorState(PistonPos.LocalX, PistonPos.Y, PistonPos.LocalZ);

    [Theory]
    [InlineData("extending")]
    [InlineData("extended")]
    public void Undo_OfEditElsewhere_KeepsPistonState(string state)
    {
        var s = Build(state);
        var before = StateOf(s);

        s.Journal.RunUnit(s.World, "置く", () => s.World.SetBlock(new WorldPos(2, 9, 2), s.Stone));
        Assert.Equal(UndoStatus.Undone, s.Journal.Undo(s.World).Status);

        Assert.Equal(before, StateOf(s));
    }

    [Theory]
    [InlineData("extending")]
    [InlineData("extended")]
    public void Undo_OfBreakingPiston_RestoresPistonState(string state)
    {
        var s = Build(state);
        var before = StateOf(s);

        s.Journal.RunUnit(s.World, "壊す", () => s.World.SetBlock(PistonPos, 0));
        s.Engine.Tick();
        Assert.Equal(UndoStatus.Undone, s.Journal.Undo(s.World).Status);

        Assert.Equal(s.Piston, s.World.GetBlock(PistonPos));
        Assert.Equal(before, StateOf(s));
        Assert.Equal(state, s.Engine.CurrentStateName(PistonPos));
    }
}
