using SandBox.Core;
using Xunit;

namespace Core.Tests;

/// <summary>
/// #7 の前提の確認: 実データのピストンを最短で繰り返し動かしても、押しの記録が重ならないこと。
/// 記録が重ならなければ、同じブロックを記録の生きている間にもう一度動かすことはない。
/// </summary>
public class PistonCycleTests
{
    private static string RealModsRoot()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null && !File.Exists(Path.Combine(dir.FullName, "project.godot"))) dir = dir.Parent;
        Assert.NotNull(dir);
        return Path.Combine(dir!.FullName, "mods");
    }

    [Fact]
    public void RealPiston_FastestRepeatedPushes_RecordsNeverOverlap()
    {
        var report = new LoadReport();
        var blocks = new BlockRegistry();
        var items = new ItemRegistry();
        var behaviors = new BehaviorRegistry();
        var animations = new AnimationRegistry();
        new ModLoader(blocks, items, report, behaviors, animations).LoadMods(RealModsRoot());
        Assert.True(behaviors.TryGet("base:piston", out var piston));

        // 信号源（1 tick ごとに on と off を切り替える）。実データのピストンは信号が 1 のとき伸び、0 で縮む。
        var lamp = new BehaviorDefinition("test:lamp", "on", new Dictionary<string, StateDefinition>
        {
            ["on"] = new StateDefinition(null, 1, new[] { new Transition(new TimerCondition(1), "off") }),
            ["off"] = new StateDefinition(null, 0, new[] { new Transition(new TimerCondition(1), "on") }),
        });

        var registry = new BlockRegistry();
        var pistonId = registry.Register(new BlockDefinition("base:piston", false, new Color32(130, 110, 80), "base:piston"));
        var headId = registry.Register(new BlockDefinition("base:piston_head", false, new Color32(130, 110, 80)));
        var stoneId = registry.Register(new BlockDefinition("base:stone", true, new Color32(128, 128, 128)));
        var lampId = registry.Register(new BlockDefinition("test:lamp", true, new Color32(255, 255, 0), "test:lamp"));
        var world = new World(registry);
        var chunk = new Chunk(new ChunkPos(0, 0));
        world.AddChunk(chunk);
        var active = new ActiveBehaviorSet();
        var engine = new BehaviorEngine(world, new Dictionary<ushort, BehaviorDefinition>
        {
            [pistonId] = piston,
            [lampId] = lamp,
        }, active, seed: 0);

        var pistonPos = new WorldPos(8, 9, 8);
        world.SetBlock(pistonPos, pistonId);
        world.SetBlock(new WorldPos(8, 9, 9), lampId);   // 信号源は後ろ
        world.SetBlock(new WorldPos(8, 9, 7), stoneId);  // 押される石
        active.Add(pistonPos);
        active.Add(new WorldPos(8, 9, 9));

        var starts = new List<(long start, int ticks)>();
        var seen = new HashSet<long>();
        for (int t = 0; t < 300; t++)
        {
            // ピストンが待機に戻り、記録も消えたら、石をまた前に置く（引き戻しは石を残すため）
            if (engine.CurrentStateName(pistonPos) == "idle" && engine.Motions.Records.Count == 0
                && world.GetBlock(new WorldPos(8, 9, 7)) == 0)
            {
                world.SetBlock(new WorldPos(8, 9, 6), 0);
                world.SetBlock(new WorldPos(8, 9, 7), stoneId);
            }
            engine.Tick();
            foreach (var r in engine.Motions.Records)
                if (r.From == new WorldPos(8, 9, 7) || r.From == new WorldPos(8, 9, 6) || r.From == new WorldPos(8, 9, 8))
                    if (seen.Add(r.StartTick * 1000 + r.From.Z)) starts.Add((r.StartTick, r.Ticks));
        }

        var dbg = string.Join(" | ", engine.Motions.Records.Select(r => $"{r.StartTick}:{r.From}->{r.To}/{r.Ticks}"));
        Assert.True(starts.Count >= 2, $"押しの記録が {starts.Count} 件しかない: {dbg} / state={engine.CurrentStateName(pistonPos)}");
        starts.Sort((a, b) => a.start.CompareTo(b.start));
        for (int i = 1; i < starts.Count; i++)
        {
            var prev = starts[i - 1];
            Assert.True(starts[i].start >= prev.start + prev.ticks,
                $"記録が重なる: 前 {prev.start}+{prev.ticks}、次 {starts[i].start}");
        }
    }
}
