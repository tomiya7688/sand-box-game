using SandBox.Core;
using Xunit;

namespace Core.Tests;

/// <summary>
/// #7 の再現: 同じブロックを、1 つ目の移動記録が生きている間に 2 つ目の記録でもう一度動かす。
/// 2 つ目の記録は 1 つ目の To セルから始まるので、古い To セルの扱いが崩れると検出できる。
/// 押しは 2 台のピストンで行う（同じ石を、ずらした 2 つのタイミングで押す）。
/// </summary>
public class PistonChainTests
{
    private static string RealModsRoot()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null && !File.Exists(Path.Combine(dir.FullName, "project.godot"))) dir = dir.Parent;
        Assert.NotNull(dir);
        return Path.Combine(dir!.FullName, "mods");
    }

    /// <summary>待ってから常に出力する信号源。wait のティック数の後に on になる。</summary>
    private static BehaviorDefinition DelayedLamp(string id, int waitTicks) => new(id, "wait", new Dictionary<string, StateDefinition>
    {
        ["wait"] = new StateDefinition(null, 0, new[] { new Transition(new TimerCondition(waitTicks), "on") }),
        ["on"] = new StateDefinition(null, 1, Array.Empty<Transition>()),
    });

    [Fact]
    public void Consecutive_Pushes_OfSameBlock_KeepRecordsConsistent()
    {
        var report = new LoadReport();
        var blocks = new BlockRegistry();
        var items = new ItemRegistry();
        var behaviors = new BehaviorRegistry();
        var animations = new AnimationRegistry();
        new ModLoader(blocks, items, report, behaviors, animations).LoadMods(RealModsRoot());
        Assert.True(behaviors.TryGet("base:piston", out var piston));

        var registry = new BlockRegistry();
        // 向きを保存するには Shape.HasFacing が要る（実データの piston.json と同じ形）
        var facingShape = new BlockShape("piston", true, new Box(new Vec3(0, 0, 0), new Vec3(1, 1, 1)), Array.Empty<ShapeArm>());
        var pistonId = registry.Register(new BlockDefinition("base:piston", false, new Color32(130, 110, 80), "base:piston",
            Shape: facingShape, Movable: false));
        registry.Register(new BlockDefinition("base:piston_head", false, new Color32(130, 110, 80)));
        var stoneId = registry.Register(new BlockDefinition("base:stone", true, new Color32(128, 128, 128)));
        var lampAId = registry.Register(new BlockDefinition("test:lamp_a", true, new Color32(255, 255, 0), "test:lamp_a"));
        var lampBId = registry.Register(new BlockDefinition("test:lamp_b", true, new Color32(255, 255, 0), "test:lamp_b"));

        // 1 つ目の押し（ピストン A）は信号源 A が先に on になった次のティックに始まる。
        // 2 つ目の押し（ピストン B）は信号源 B をもう 1 ティック遅らせて、1 つ目の記録の最中に始める。
        const int waitA = 3;
        var lampA = DelayedLamp("test:lamp_a", waitA);
        var lampB = DelayedLamp("test:lamp_b", waitA + 1);

        var world = new World(registry);
        var chunk = new Chunk(new ChunkPos(0, 0));
        world.AddChunk(chunk);
        var active = new ActiveBehaviorSet();
        var engine = new BehaviorEngine(world, new Dictionary<ushort, BehaviorDefinition>
        {
            [pistonId] = piston,
            [lampAId] = lampA,
            [lampBId] = lampB,
        }, active, seed: 0);

        // 石は S0 = (8,9,7)。ピストン A は (8,9,8) を北（-Z）へ向け、石を S1 = (8,9,6) へ押す。
        // ピストン B は (9,9,6) を西（-X）へ向け、S1 の石を S2 = (7,9,6) へ押す。
        var s0 = new WorldPos(8, 9, 7);
        var s1 = new WorldPos(8, 9, 6);
        var s2 = new WorldPos(7, 9, 6);
        var pistonA = new WorldPos(8, 9, 8);
        var pistonB = new WorldPos(9, 9, 6);
        var lampAPos = new WorldPos(8, 9, 9);
        var lampBPos = new WorldPos(10, 9, 6);

        world.SetBlock(pistonA, pistonId, Facing.North);
        world.SetBlock(pistonB, pistonId, Facing.West);
        world.SetBlock(lampAPos, lampAId);
        world.SetBlock(lampBPos, lampBId);
        world.SetBlock(s0, stoneId);
        active.Add(pistonA);
        active.Add(pistonB);
        active.Add(lampAPos);
        active.Add(lampBPos);

        // t0 は 1 つ目の記録（S0 から始まる）が作られたティック
        long? t0 = null;
        for (int i = 0; i < 200 && t0 is null; i++)
        {
            engine.Tick();
            foreach (var r in engine.Motions.Records)
                if (r.From == s0) t0 = r.StartTick;
        }
        Assert.True(t0 is not null, "1 つ目の押しの記録が作られなかった");
        long start = t0!.Value;

        // t0 から t0+4 まで、各ティックで検査する（t0 は今のティック）
        CheckTick(world, engine, stoneId, s0, s1, s2, start);
        while (engine.TickCount < start + 4)
        {
            engine.Tick();

            // 前提: 2 つ目の押しが 1 つ目の記録の最中（t0+1）に始まっていること。ここが崩れると再現にならない。
            if (engine.TickCount == start + 1)
                Assert.True(engine.Motions.Records.Any(r => r.From == s1 && r.To == s2 && r.StartTick == start + 1),
                    $"2 つ目の押しが t0+1 に始まらない: t0={start} records={string.Join(" | ", engine.Motions.Records.Select(r => $"{r.StartTick}:{r.From}->{r.To}/{r.Ticks}"))}");

            CheckTick(world, engine, stoneId, s0, s1, s2, start);
        }
    }

    /// <summary>1 ティック分の検査（a: 石は 1 か所だけにある、b: 生きている記録の To は空気でない、c: To == S1 の生きた記録は高々 1 つ）。</summary>
    private static void CheckTick(World world, BehaviorEngine engine, ushort stoneId,
        WorldPos s0, WorldPos s1, WorldPos s2, long start)
    {
        long now = engine.TickCount;
        string where = $"tick={now} (t0={start})";
        string dbg = string.Join(" | ", engine.Motions.Records.Select(r => $"{r.StartTick}:{r.From}->{r.To}/{r.Ticks}"));

        // (a) 石の位置は S0・S1・S2 のどれか 1 か所だけ。t0+2 以降は S2 にある
        var stoneCells = new[] { s0, s1, s2 }.Where(p => world.GetBlock(p) == stoneId).ToArray();
        Assert.True(stoneCells.Length == 1,
            $"(a) {where}: 石のあるセルが {stoneCells.Length} 個 (記録: {dbg})");
        if (now >= start + 2)
            Assert.True(stoneCells[0] == s2, $"(a) {where}: t0+2 以降の石は S2 にあるべき (実際 {stoneCells[0]}, 記録: {dbg})");

        // (b) 生きている記録は、期限切れでなく、To が空気でない
        foreach (var r in engine.Motions.Records)
        {
            Assert.True(now < r.StartTick + r.Ticks,
                $"(b) {where}: 期限切れの記録が残っている {r.StartTick}:{r.From}->{r.To}/{r.Ticks}");
            Assert.True(world.GetBlock(r.To) != 0,
                $"(b) {where}: 生きている記録の To が空気 {r.StartTick}:{r.From}->{r.To}/{r.Ticks} (記録: {dbg})");
        }

        // (c) To == S1 の生きた記録は高々 1 つ
        int toS1 = engine.Motions.Records.Count(r => r.To == s1);
        Assert.True(toS1 <= 1, $"(c) {where}: To == S1 の生きた記録が {toS1} 個 (記録: {dbg})");
    }
}
