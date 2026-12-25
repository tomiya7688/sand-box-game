using ModCheck;
using SandBox.Core;

namespace Core.Tests;

/// <summary>実 mods/base のピストン・粘着ピストン・ピストンの頭を、実データのまま通しで動かして確かめる。</summary>
public class PistonSamplesTests
{
    private static string RealModsRoot()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null && !File.Exists(Path.Combine(dir.FullName, "project.godot"))) dir = dir.Parent;
        Assert.NotNull(dir);
        return Path.Combine(dir!.FullName, "mods");
    }

    private sealed class Rig
    {
        public LoadReport Report { get; } = new();
        public BlockRegistry Blocks { get; } = new();
        public ItemRegistry Items { get; } = new();
        public BehaviorRegistry Behaviors { get; } = new();
        public AnimationRegistry Animations { get; } = new();
        public World World { get; private set; } = null!;
        public BehaviorEngine Engine { get; private set; } = null!;

        public Rig()
        {
            new ModLoader(Blocks, Items, Report, Behaviors, Animations).LoadMods(RealModsRoot());
            World = new World(Blocks);
            World.AddChunk(new Chunk(new ChunkPos(0, 0)));
            World.AddChunk(new Chunk(new ChunkPos(1, 0)));
            Engine = Bind(World);
        }

        public BehaviorEngine Bind(World world)
        {
            var map = new Dictionary<ushort, BehaviorDefinition>();
            for (ushort id = 0; id < Blocks.Count; id++)
            {
                var b = Blocks.Get(id).Behavior;
                if (b is not null && Behaviors.TryGet(b, out var def)) map[id] = def;
            }
            var active = new ActiveBehaviorSet();
            world.BindBehaviors(map, active);
            return new BehaviorEngine(world, map, active, seed: 0);
        }

        public void Place(string block, WorldPos p, Facing facing = Facing.North) =>
            World.SetBlock(p, Blocks.IdOf(block), facing);

        public string Name(WorldPos p) => Blocks.Get(World.GetBlock(p)).Name;

        public string? State(WorldPos p) => Engine.CurrentStateName(p);

        public void Ticks(int n) { for (var i = 0; i < n; i++) Engine.Tick(); }
    }

    private static readonly WorldPos PistonPos = new(5, 5, 5);
    private static readonly WorldPos LeverPos = new(5, 5, 6);

    private static Rig Setup(string piston, int stones, Facing facing = Facing.East)
    {
        var r = new Rig();
        r.Place(piston, PistonPos, facing);
        r.Place("base:lever", LeverPos);
        for (var i = 0; i < stones; i++) r.Place("base:stone", new WorldPos(6 + i, 5, 5));
        return r;
    }

    private static void Extend(Rig r)
    {
        r.Engine.Interact(LeverPos);
        r.Ticks(2);
    }

    [Fact]
    public void RealMods_PistonSamplesLoadWithoutWarnings()
    {
        var r = new Rig();
        Assert.Empty(r.Report.Warnings);
        foreach (var id in new[] { "base:piston", "base:sticky_piston", "base:piston_head" })
            Assert.True(r.Blocks.TryIdOf(id, out _), id);
        Assert.True(r.Behaviors.TryGet("base:piston", out var piston));
        Assert.True(r.Behaviors.TryGet("base:sticky_piston", out var sticky));
        Assert.True(r.Items.TryIdOf("base:piston_item", out _));
        Assert.True(r.Items.TryIdOf("base:sticky_piston_item", out _));

        Assert.False(r.Blocks.Get(r.Blocks.IdOf("base:piston")).Movable);
        Assert.False(r.Blocks.Get(r.Blocks.IdOf("base:sticky_piston")).Movable);
        Assert.False(r.Blocks.Get(r.Blocks.IdOf("base:piston_head")).Movable);
        Assert.True(r.Blocks.Get(r.Blocks.IdOf("base:stone")).Movable);

        var push = Assert.IsType<PushEffect>(Assert.Single(piston.States["extending"].OnEnter));
        Assert.Equal("base:piston_head", push.Fill);
        var retract = Assert.IsType<RetractEffect>(Assert.Single(piston.States["retracting"].OnEnter));
        Assert.Equal("base:piston_head", retract.Clear);
        Assert.Equal(0, retract.Pull);
        var stickyRetract = Assert.IsType<RetractEffect>(Assert.Single(sticky.States["retracting"].OnEnter));
        Assert.Equal(1, stickyRetract.Pull);
    }

    [Fact]
    public void Piston_PushesStoneWhenLeverOn()
    {
        var r = Setup("base:piston", 1);
        Assert.Equal("idle", r.State(PistonPos));
        r.Engine.Interact(LeverPos);
        r.Ticks(1);
        Assert.Equal("idle", r.State(PistonPos));
        r.Ticks(1);
        Assert.Equal("extending", r.State(PistonPos));
        Assert.Equal("base:stone", r.Name(new WorldPos(7, 5, 5)));
        Assert.Equal("base:piston_head", r.Name(new WorldPos(6, 5, 5)));
        r.Ticks(2);
        Assert.Equal("extended", r.State(PistonPos));
    }

    [Fact]
    public void Piston_RetractsWhenLeverOff()
    {
        var r = Setup("base:piston", 1);
        Extend(r);
        r.Ticks(2);
        Assert.Equal("extended", r.State(PistonPos));

        r.Engine.Interact(LeverPos);
        r.Ticks(1);
        Assert.Equal("extended", r.State(PistonPos));
        r.Ticks(1);
        Assert.Equal("retracting", r.State(PistonPos));
        Assert.Equal("base:air", r.Name(new WorldPos(6, 5, 5)));
        Assert.Equal("base:stone", r.Name(new WorldPos(7, 5, 5)));
        r.Ticks(2);
        Assert.Equal("idle", r.State(PistonPos));
        Assert.Equal("base:stone", r.Name(new WorldPos(7, 5, 5)));
        Assert.Equal("base:air", r.Name(new WorldPos(6, 5, 5)));
    }

    [Fact]
    public void Piston_PushesTwelveStones_Succeeds()
    {
        var r = Setup("base:piston", 12);
        Extend(r);
        Assert.Equal("extending", r.State(PistonPos));
        Assert.Equal("base:piston_head", r.Name(new WorldPos(6, 5, 5)));
        for (var x = 7; x <= 18; x++) Assert.Equal("base:stone", r.Name(new WorldPos(x, 5, 5)));
        Assert.Equal("base:air", r.Name(new WorldPos(19, 5, 5)));
    }

    [Fact]
    public void Piston_ThirteenStones_StaysIdleAndWorldUnchanged()
    {
        var r = Setup("base:piston", 13);
        Extend(r);
        r.Ticks(4);
        Assert.Equal("idle", r.State(PistonPos));
        for (var x = 6; x <= 18; x++) Assert.Equal("base:stone", r.Name(new WorldPos(x, 5, 5)));
        Assert.Equal("base:air", r.Name(new WorldPos(19, 5, 5)));
        Assert.DoesNotContain("base:piston_head", Enumerable.Range(6, 14).Select(x => r.Name(new WorldPos(x, 5, 5))));
    }

    [Fact]
    public void Piston_ImmovableBlockInColumn_StaysIdleAndWorldUnchanged()
    {
        // 押す列の 2 個目が movable:false（piston_head）。石が 1 個あっても、列全体を動かさない。
        var r = Setup("base:piston", 0);
        r.Place("base:stone", new WorldPos(6, 5, 5));
        r.Place("base:piston_head", new WorldPos(7, 5, 5));
        Extend(r);
        r.Ticks(4);
        Assert.Equal("idle", r.State(PistonPos));
        Assert.Equal("base:stone", r.Name(new WorldPos(6, 5, 5)));
        Assert.Equal("base:piston_head", r.Name(new WorldPos(7, 5, 5)));
        Assert.Equal("base:air", r.Name(new WorldPos(8, 5, 5)));
    }

    [Fact]
    public void StickyPiston_PullsBlockBack()
    {
        var r = Setup("base:sticky_piston", 1);
        Extend(r);
        r.Ticks(2);
        Assert.Equal("extended", r.State(PistonPos));
        Assert.Equal("base:stone", r.Name(new WorldPos(7, 5, 5)));
        Assert.Equal("base:piston_head", r.Name(new WorldPos(6, 5, 5)));

        r.Engine.Interact(LeverPos);
        r.Ticks(2);
        Assert.Equal("retracting", r.State(PistonPos));
        Assert.Equal("base:stone", r.Name(new WorldPos(6, 5, 5)));
        Assert.Equal("base:air", r.Name(new WorldPos(7, 5, 5)));
        r.Ticks(2);
        Assert.Equal("idle", r.State(PistonPos));
        Assert.Equal("base:stone", r.Name(new WorldPos(6, 5, 5)));
    }

    [Fact]
    public void Piston_FacingNorth_PushesNorth()
    {
        var r = new Rig();
        var lever = new WorldPos(6, 5, 5);
        r.Place("base:piston", PistonPos, Facing.North);
        r.Place("base:lever", lever);
        r.Place("base:stone", new WorldPos(5, 5, 4));
        r.Engine.Interact(lever);
        r.Ticks(2);
        Assert.Equal("extending", r.State(PistonPos));
        Assert.Equal("base:stone", r.Name(new WorldPos(5, 5, 3)));
        Assert.Equal("base:piston_head", r.Name(new WorldPos(5, 5, 4)));
    }

    [Fact]
    public void Piston_SaveAndReload_KeepsExtendedStateAndHead()
    {
        var r = Setup("base:piston", 1);
        Extend(r);
        r.Ticks(2);
        Assert.Equal("extended", r.State(PistonPos));

        var serializer = new ChunkSerializer();
        var reloaded = new World(r.Blocks);
        foreach (var pos in new[] { new ChunkPos(0, 0), new ChunkPos(1, 0) })
        {
            var bytes = serializer.Serialize(r.World.GetChunk(pos)!, r.Blocks);
            var result = serializer.Deserialize(bytes, pos, r.Blocks);
            Assert.False(result.Corrupt);
            reloaded.AddChunk(result.Chunk!);
        }
        var engine = r.Bind(reloaded);
        Assert.Equal("extended", engine.CurrentStateName(PistonPos));
        Assert.Equal("base:piston_head", r.Blocks.Get(reloaded.GetBlock(new WorldPos(6, 5, 5))).Name);
        Assert.Equal("base:stone", r.Blocks.Get(reloaded.GetBlock(new WorldPos(7, 5, 5))).Name);
        Assert.Equal(Facing.East, reloaded.GetFacing(PistonPos));
        Assert.Equal(Facing.East, reloaded.GetFacing(new WorldPos(6, 5, 5)));
    }

    [Fact]
    public void ModCheck_RealMods_ReturnsZero()
    {
        Assert.Equal(0, ModCheckRunner.Run(new[] { RealModsRoot() }, new StringWriter()));
    }
}
