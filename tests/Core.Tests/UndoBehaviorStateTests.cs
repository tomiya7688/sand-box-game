using SandBox.Core;
using Xunit;

namespace Core.Tests;

// 動きを持つブロックを上書きした操作を取り消すと、状態と経過 tick も元に戻る。
public class UndoBehaviorStateTests
{
    private static readonly WorldPos Clock = new(5, 5, 5);

    private static (World world, Chunk chunk, BehaviorEngine engine, BlockRegistry blocks) Make()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null && !File.Exists(Path.Combine(dir.FullName, "project.godot"))) dir = dir.Parent;
        Assert.NotNull(dir);

        var blocks = new BlockRegistry();
        var behaviors = new BehaviorRegistry();
        new ModLoader(blocks, new ItemRegistry(), new LoadReport(), behaviors, new AnimationRegistry())
            .LoadMods(Path.Combine(dir!.FullName, "mods"));
        var map = new Dictionary<ushort, BehaviorDefinition>();
        for (ushort id = 0; id < blocks.Count; id++)
        {
            var b = blocks.Get(id).Behavior;
            if (b is not null && behaviors.TryGet(b, out var def)) map[id] = def;
        }
        var world = new World(blocks);
        var chunk = new Chunk(new ChunkPos(0, 0));
        world.AddChunk(chunk);
        var active = new ActiveBehaviorSet();
        world.BindBehaviors(map, active);
        return (world, chunk, new BehaviorEngine(world, map, active, seed: 0), blocks);
    }

    private static BlockBehaviorState? StateAt(Chunk chunk) => chunk.GetBehaviorState(Clock.LocalX, Clock.Y, Clock.LocalZ);

    // clock.json は 10 tick で on になる。13 tick 後は初期値ではない on の途中。
    private static BlockBehaviorState PlaceRunningClock(World world, Chunk chunk, BehaviorEngine engine, BlockRegistry blocks)
    {
        world.SetBlock(Clock, blocks.IdOf("base:clock"));
        for (var i = 0; i < 13; i++) engine.Tick();
        var state = StateAt(chunk)!.Value;
        Assert.Equal("on", state.CurrentState);
        Assert.True(state.TicksInState > 0);
        return state;
    }

    [Fact]
    public void Undo_RestoresBehaviorStateAndTimer_OfOverwrittenBlock()
    {
        var (world, chunk, engine, blocks) = Make();
        var before = PlaceRunningClock(world, chunk, engine, blocks);
        var journal = new UndoJournal();
        world.Journal = journal;

        journal.RunUnit(world, "上書き", () => world.SetBlock(Clock, blocks.IdOf("base:stone")));
        Assert.Equal(UndoStatus.Undone, journal.Undo(world).Status);

        Assert.Equal(before, StateAt(chunk));
    }

    [Fact]
    public void RollBack_OverCellLimit_RestoresBehaviorStateAndTimer()
    {
        var (world, chunk, engine, blocks) = Make();
        var before = PlaceRunningClock(world, chunk, engine, blocks);
        var journal = new UndoJournal(maxCells: 1);
        world.Journal = journal;
        var stone = blocks.IdOf("base:stone");

        journal.RunUnit(world, "大きい", () =>
        {
            world.SetBlock(Clock, stone);
            world.SetBlock(new WorldPos(8, 5, 5), stone);
        });

        Assert.Equal(before, StateAt(chunk));
    }
}
