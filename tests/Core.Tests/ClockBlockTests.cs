using SandBox.Core;

namespace Core.Tests;

/// <summary>
/// 実 mods/base の点滅ブロック（base:clock）が読め、timer で on / off を繰り返し、
/// on のあいだ隣の遅延ブロックへ信号を出すことを確かめる。
/// </summary>
public class ClockBlockTests
{
    /// <summary>mods/base/behaviors/clock.json の timer と揃える（on と off の各待ち時間）。</summary>
    private const int HalfPeriodTicks = 10;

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

        public Rig(string modsRoot)
        {
            new ModLoader(Blocks, Items, Report, Behaviors, Animations).LoadMods(modsRoot);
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
            Engine = new BehaviorEngine(World, map, active, seed: 0);
        }

        public void Place(string block, WorldPos p, Facing facing = Facing.North) =>
            World.SetBlock(p, Blocks.IdOf(block), facing);

        public string State(WorldPos p) => Chunk.GetBehaviorState(p.LocalX, p.Y, p.LocalZ)!.Value.CurrentState;

        public void Ticks(int n) { for (var i = 0; i < n; i++) Engine.Tick(); }
    }

    private static readonly WorldPos Clock = new(5, 5, 5);
    private static readonly WorldPos Delay = new(6, 5, 5);

    private static Rig NewRealRig()
    {
        var rig = new Rig(RealModsRoot());
        rig.Place("base:clock", Clock);
        rig.Place("base:delay", Delay);
        return rig;
    }

    [Fact]
    public void Clock_BlockAndBehaviorLoadWithoutWarnings()
    {
        var rig = new Rig(RealModsRoot());
        Assert.Empty(rig.Report.Warnings);
        Assert.True(rig.Blocks.TryIdOf("base:clock", out var id));
        Assert.Equal("base:clock", rig.Blocks.Get(id).Behavior);
        Assert.True(rig.Behaviors.TryGet("base:clock", out var def));
        Assert.Equal("off", def.Initial);
        Assert.Equal(new[] { "off", "on" }, def.States.Keys.OrderBy(k => k, StringComparer.Ordinal).ToArray());
        Assert.Equal(15, def.States["on"].Signal);
        Assert.Equal(0, def.States["off"].Signal ?? 0);
    }

    [Fact]
    public void Clock_AlternatesOnAndOffByTimer()
    {
        var rig = NewRealRig();
        Assert.Equal("off", rig.State(Clock));

        // off で HalfPeriodTicks 待つと on へ、on で同じだけ待つと off へ戻る。周期を繰り返す
        for (var cycle = 0; cycle < 3; cycle++)
        {
            rig.Ticks(HalfPeriodTicks - 1);
            Assert.Equal("off", rig.State(Clock));
            rig.Ticks(1);
            Assert.Equal("on", rig.State(Clock));

            rig.Ticks(HalfPeriodTicks - 1);
            Assert.Equal("on", rig.State(Clock));
            rig.Ticks(1);
            Assert.Equal("off", rig.State(Clock));
        }
    }

    [Fact]
    public void Clock_SignalReachesNeighborWhileOn()
    {
        var rig = NewRealRig();
        Assert.Equal("idle", rig.State(Delay));

        // 点滅が on になり、その次の tick で隣の遅延ブロックが信号を受けて待ちに入る
        var seen = 0;
        while (rig.State(Clock) != "on" && seen < 100) { rig.Ticks(1); seen++; }
        Assert.Equal("on", rig.State(Clock));
        var waited = 0;
        while (rig.State(Delay) != "waiting" && waited < 5) { rig.Ticks(1); waited++; }
        Assert.Equal("waiting", rig.State(Delay));
    }
}
