using SandBox.Core;

namespace Core.Tests;

/// <summary>
/// 実 mods/base の遅延ブロック（base:delay）が、入力から一定 tick 後に出力へ変わることを確かめる。
/// 遅延中に入力が切れたら取り消して idle に戻ることも確かめる。
/// </summary>
public class DelayBlockTests
{
    /// <summary>mods/base の遅延ブロックの待ち時間（tick）。mods/base/behaviors/delay.json の timer と揃える。</summary>
    private const int DelayTicks = 10;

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
            Engine = new BehaviorEngine(World, map, active);
        }

        public void Place(string block, WorldPos p, Facing facing = Facing.North) =>
            World.SetBlock(p, Blocks.IdOf(block), facing);

        public string State(WorldPos p) => Chunk.GetBehaviorState(p.LocalX, p.Y, p.LocalZ)!.Value.CurrentState;

        public void Ticks(int n) { for (var i = 0; i < n; i++) Engine.Tick(); }
    }

    private static readonly WorldPos Lever = new(5, 5, 5);
    private static readonly WorldPos Delay = new(6, 5, 5);

    private static Rig NewRealRig()
    {
        var rig = new Rig(RealModsRoot());
        rig.Place("base:lever", Lever);
        rig.Place("base:delay", Delay);
        return rig;
    }

    /// <summary>1 tick ずつ進め、条件を満たすまで（最大 limit 回）進める。満たした回数を返す。</summary>
    private static int TicksUntil(Rig rig, Func<bool> done, int limit = 100)
    {
        for (var i = 1; i <= limit; i++)
        {
            rig.Ticks(1);
            if (done()) return i;
        }
        throw new Xunit.Sdk.XunitException($"{limit} tick 以内に条件を満たしませんでした");
    }

    [Fact]
    public void Delay_BlockAndBehaviorLoadWithoutWarnings()
    {
        var rig = new Rig(RealModsRoot());
        Assert.Empty(rig.Report.Warnings);
        Assert.True(rig.Blocks.TryIdOf("base:delay", out var id));
        Assert.Equal("base:delay", rig.Blocks.Get(id).Behavior);
        Assert.True(rig.Behaviors.TryGet("base:delay", out var def));
        Assert.Equal("idle", def.Initial);
        Assert.Equal(new[] { "idle", "on", "waiting" }, def.States.Keys.OrderBy(k => k, StringComparer.Ordinal).ToArray());
    }

    [Fact]
    public void Delay_OutputChangesAfterDelayTicks()
    {
        var rig = NewRealRig();
        rig.Ticks(1);
        Assert.Equal("idle", rig.State(Delay));

        // レバーを入れる。次の tick で遅延ブロックが入力を受け、待ちに入る
        rig.Engine.Interact(Lever);
        TicksUntil(rig, () => rig.State(Delay) == "waiting");

        // 待ち始めてから DelayTicks tick 後に出力（on）へ変わる
        var seen = 0;
        while (rig.State(Delay) == "waiting" && seen < 100) { rig.Ticks(1); seen++; }
        Assert.Equal("on", rig.State(Delay));
        Assert.Equal(DelayTicks, seen);
    }

    [Fact]
    public void Delay_CancelsAndReturnsToIdleWhenInputDropsWhileWaiting()
    {
        var rig = NewRealRig();
        rig.Engine.Interact(Lever);
        TicksUntil(rig, () => rig.State(Delay) == "waiting");

        // 待ちの途中でレバーを切る。入力が切れたら取り消して idle に戻る
        rig.Ticks(3);
        rig.Engine.Interact(Lever);
        TicksUntil(rig, () => rig.State(Delay) == "idle");

        // 取り消した後、待ち時間が過ぎても出力しない
        for (var i = 0; i < DelayTicks + 10; i++)
        {
            rig.Ticks(1);
            Assert.NotEqual("on", rig.State(Delay));
        }
        Assert.Equal("idle", rig.State(Delay));
    }

    // 未実装: BehaviorJson の timer は上限を見ていない（src/Core の変更が必要。今回は JSON のみの指示のため保留）。
    // 上限を入れたら Skip を外す。
    [Fact(Skip = "src/Core/Behavior/BehaviorJson.cs の timer に上限 EffectLimits.MaxTicks が無い。src/Core の変更は今回の範囲外")]
    public void Delay_TimerAboveMaxIsRejected()
    {
        // timer 21 は上限 20（EffectLimits.MaxTicks）を超えるので、読込時に警告が出て行動定義は登録されない
        var root = Path.Combine(Path.GetTempPath(), "delay-bad-" + Guid.NewGuid().ToString("N"));
        var modDir = Path.Combine(root, "t", "behaviors");
        Directory.CreateDirectory(modDir);
        try
        {
            File.WriteAllText(Path.Combine(modDir, "bad.json"), """
            {
              "id": "t:bad",
              "initial": "idle",
              "states": {
                "idle": { "transitions": [ { "when": { "signal_at_least": 1 }, "to": "waiting" } ] },
                "waiting": { "transitions": [ { "when": { "timer": 21 }, "to": "idle" } ] }
              }
            }
            """);
            var rig = new Rig(root);
            Assert.NotEmpty(rig.Report.Warnings);
            Assert.False(rig.Behaviors.TryGet("t:bad", out _));
        }
        finally
        {
            Directory.Delete(root, true);
        }
    }
}
