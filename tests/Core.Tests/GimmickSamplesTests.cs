using ModCheck;
using SandBox.Core;

namespace Core.Tests;

/// <summary>実 mods/ のレバー・ボタン・風車・蝶番の扉・連動扉を通しで動かして確かめる。</summary>
public class GimmickSamplesTests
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
        public World World { get; }
        public Chunk Chunk { get; }
        public BehaviorEngine Engine { get; }

        public Rig()
        {
            new ModLoader(Blocks, Items, Report, Behaviors, Animations).LoadMods(RealModsRoot());
            World = new World(Blocks);
            Chunk = new Chunk(new ChunkPos(0, 0));
            World.AddChunk(Chunk);
            var map = new Dictionary<ushort, BehaviorDefinition>();
            for (ushort id = 0; id < Blocks.Count; id++)
            {
                var b = Blocks.Get(id).Behavior;
                if (b is not null && Behaviors.TryGet(b, out var def)) map[id] = def;
            }
            var active = new ActiveBehaviorSet();
            World.BindBehaviors(map, active);
            Engine = new BehaviorEngine(World, map, active);
        }

        public void Place(string block, WorldPos p, Facing facing = Facing.North) =>
            World.SetBlock(p, Blocks.IdOf(block), facing);

        public string State(WorldPos p) => Chunk.GetBehaviorState(p.LocalX, p.Y, p.LocalZ)!.Value.CurrentState;

        public void Ticks(int n) { for (var i = 0; i < n; i++) Engine.Tick(); }
    }

    private static readonly WorldPos Lever = new(5, 5, 5);
    private static readonly WorldPos Door = new(6, 5, 5);

    [Fact]
    public void RealMods_GimmicksLoadWithoutWarnings()
    {
        var r = new Rig();
        Assert.Empty(r.Report.Warnings);
        foreach (var id in new[] { "base:lever", "base:button", "demo:windmill", "demo:hinged_door", "demo:linked_door" })
        {
            Assert.True(r.Blocks.TryIdOf(id, out _), id);
            Assert.True(r.Behaviors.TryGet(id, out _), id);
            Assert.True(r.Items.TryIdOf(id + "_item", out _), id + "_item");
        }
        var added = new[]
        {
            "base:lever_on", "base:lever_off", "base:button_press", "base:button_release",
            "demo:windmill_spin", "demo:door_open", "demo:door_close", "demo:door_held",
        };
        foreach (var id in added) Assert.True(r.Animations.TryGet(id, out _), id);
        Assert.Equal(added.Length + 3, r.Animations.Count); // base:door_open / door_close / door_held を含む

        Assert.True(r.Animations.TryGet("demo:windmill_spin", out var spin));
        Assert.True(spin.Loop);
        Assert.True(r.Animations.TryGet("demo:door_open", out var open));
        Assert.Equal(new Vec3(0, 0.5f, 0.5f), open.Pivot);
        Assert.Equal(Ease.Out, open.Keyframes[0].Ease);
    }

    [Fact]
    public void Lever_OpensAndClosesAdjacentDoor()
    {
        var r = new Rig();
        r.Place("base:lever", Lever);
        r.Place("demo:hinged_door", Door, Facing.East);

        r.Engine.Interact(Lever);
        r.Ticks(1);
        Assert.Equal("on", r.State(Lever));
        r.Ticks(1);
        Assert.Equal("opening", r.State(Door));
        r.Ticks(10);
        Assert.Equal("open", r.State(Door));

        r.Engine.Interact(Lever);
        r.Ticks(1);
        Assert.Equal("off", r.State(Lever));
        Assert.Equal("open", r.State(Door));
        r.Ticks(1);
        Assert.Equal("closing", r.State(Door));
        r.Ticks(10);
        Assert.Equal("closed", r.State(Door));
    }

    [Fact]
    public void Button_OpensDoorForTwentyTicks()
    {
        var r = new Rig();
        r.Place("base:button", Lever);
        r.Place("demo:hinged_door", Door, Facing.East);

        r.Engine.Interact(Lever);
        r.Ticks(1);
        Assert.Equal("pressed", r.State(Lever));
        r.Ticks(1);
        Assert.Equal("opening", r.State(Door));
        r.Ticks(10);
        Assert.Equal("open", r.State(Door));
        r.Ticks(9);
        Assert.Equal("idle", r.State(Lever));
        Assert.Equal("open", r.State(Door));
        r.Ticks(1);
        Assert.Equal("closing", r.State(Door));
    }

    [Fact]
    public void LinkedDoor_FollowsHingedDoorByNeighbor()
    {
        var r = new Rig();
        var linked = new WorldPos(6, 5, 4);
        r.Place("base:lever", Lever);
        r.Place("demo:hinged_door", Door, Facing.East);
        r.Place("demo:linked_door", linked, Facing.East);

        r.Engine.Interact(Lever);
        r.Ticks(12);
        Assert.Equal("open", r.State(Door));
        r.Ticks(1);
        Assert.Equal("opening", r.State(linked));
        r.Ticks(10);
        Assert.Equal("open", r.State(linked));

        r.Engine.Interact(Lever);
        r.Ticks(2);
        Assert.Equal("closing", r.State(Door));
        r.Ticks(1);
        Assert.Equal("closing", r.State(linked));
    }

    [Fact]
    public void LinkedDoor_IgnoresDoorOnTheWrongSide()
    {
        var r = new Rig();
        var linked = new WorldPos(6, 5, 6);
        r.Place("base:lever", Lever);
        r.Place("demo:hinged_door", Door, Facing.East);
        r.Place("demo:linked_door", linked, Facing.East);

        r.Engine.Interact(Lever);
        r.Ticks(12);
        Assert.Equal("open", r.State(Door));
        r.Ticks(5);
        Assert.Equal("closed", r.State(linked));
    }

    [Fact]
    public void Windmill_SpinsForever()
    {
        var r = new Rig();
        var p = new WorldPos(5, 5, 5);
        r.Place("demo:windmill", p, Facing.North);

        r.Ticks(1);
        Assert.Equal("spin", r.State(p));
        r.Ticks(499);
        Assert.Equal("spin", r.State(p));

        var play = r.Engine.CurrentPlayback(p)!.Value;
        Assert.Equal("demo:windmill_spin", play.AnimationId);
        Assert.Equal(0f, play.StartSeconds);

        Assert.True(r.Animations.TryGet("demo:windmill_spin", out var def));
        Assert.Equal(90f, KeyframeSampler.Sample(def, 1.0f).Rotation.Z, 1e-3);
        Assert.Equal(90f, KeyframeSampler.Sample(def, 5.0f).Rotation.Z, 1e-3);
        Assert.Equal(-90f, KeyframeSampler.Sample(def, 1.0f, Facing.East).YawDegrees);
    }

    [Fact]
    public void ModCheck_RealMods_ReturnsZero()
    {
        Assert.Equal(0, ModCheckRunner.Run(new[] { RealModsRoot() }, new StringWriter()));
    }
}
