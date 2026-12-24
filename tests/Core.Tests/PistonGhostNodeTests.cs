using SandBox.Core;
using Xunit;

namespace Core.Tests;

/// <summary>
/// #7 の再現: 同じブロックを連続して動かした後、移動の記録が期限切れになったら、
/// 表示用のスライドノードを解放できること（残らないこと）。
/// 前提の押しは PistonChainTests と同じ（ピストン A → ピストン B で同じ石を続けて押す）。
/// </summary>
public class PistonGhostNodeTests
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
    public void ConsecutiveSameBlockMoves_LeaveNoGhostRecord()
    {
        var report = new LoadReport();
        var blocks = new BlockRegistry();
        var items = new ItemRegistry();
        var behaviors = new BehaviorRegistry();
        var animations = new AnimationRegistry();
        new ModLoader(blocks, items, report, behaviors, animations).LoadMods(RealModsRoot());
        Assert.True(behaviors.TryGet("base:piston", out var piston));

        var registry = new BlockRegistry();
        var facingShape = new BlockShape("piston", true, new Box(new Vec3(0, 0, 0), new Vec3(1, 1, 1)), Array.Empty<ShapeArm>());
        var pistonId = registry.Register(new BlockDefinition("base:piston", false, new Color32(130, 110, 80), "base:piston",
            Shape: facingShape, Movable: false));
        registry.Register(new BlockDefinition("base:piston_head", false, new Color32(130, 110, 80)));
        var stoneId = registry.Register(new BlockDefinition("base:stone", true, new Color32(128, 128, 128)));
        var lampAId = registry.Register(new BlockDefinition("test:lamp_a", true, new Color32(255, 255, 0), "test:lamp_a"));
        var lampBId = registry.Register(new BlockDefinition("test:lamp_b", true, new Color32(255, 255, 0), "test:lamp_b"));

        const int waitA = 3;
        var world = new World(registry);
        var chunk = new Chunk(new ChunkPos(0, 0));
        world.AddChunk(chunk);
        var active = new ActiveBehaviorSet();
        var engine = new BehaviorEngine(world, new Dictionary<ushort, BehaviorDefinition>
        {
            [pistonId] = piston,
            [lampAId] = DelayedLamp("test:lamp_a", waitA),
            [lampBId] = DelayedLamp("test:lamp_b", waitA + 1),
        }, active);

        // 同じ石を 2 回続けて押す（S0 → S1 → S2）。PistonChainTests と同じ配置
        var s0 = new WorldPos(8, 9, 7);
        var s1 = new WorldPos(8, 9, 6);
        var s2 = new WorldPos(7, 9, 6);
        var pistonA = new WorldPos(8, 9, 8);
        var pistonB = new WorldPos(9, 9, 6);

        world.SetBlock(pistonA, pistonId, Facing.North);
        world.SetBlock(pistonB, pistonId, Facing.West);
        world.SetBlock(new WorldPos(8, 9, 9), lampAId);
        world.SetBlock(new WorldPos(10, 9, 6), lampBId);
        world.SetBlock(s0, stoneId);
        active.Add(pistonA);
        active.Add(pistonB);
        active.Add(new WorldPos(8, 9, 9));
        active.Add(new WorldPos(10, 9, 6));

        var observed = new List<MotionRecord>();
        void Observe()
        {
            foreach (var r in engine.Motions.Records)
                if (!observed.Contains(r)) observed.Add(r);
        }

        long? t0 = null;
        for (int i = 0; i < 200 && t0 is null; i++)
        {
            engine.Tick();
            Observe();
            foreach (var r in engine.Motions.Records)
                if (r.From == s0) t0 = r.StartTick;
        }
        Assert.True(t0 is not null, "1 つ目の押しの記録が作られなかった");

        // すべての記録が期限切れになるまで進める
        long until = t0!.Value + 20;
        while (engine.TickCount < until)
        {
            engine.Tick();
            Observe();
        }

        // 前提: 同じ石が S0→S1 と S1→S2 の 2 回動いた
        Assert.True(observed.Any(r => r.From == s0 && r.To == s1), "S0→S1 の移動が記録されなかった");
        Assert.True(observed.Any(r => r.From == s1 && r.To == s2), "S1→S2 の移動が記録されなかった");
        Assert.Equal(stoneId, world.GetBlock(s2));

        // 移動が終わったあと、動きの記録は 1 件も残らない
        Assert.True(engine.Motions.Records.Count == 0,
            $"移動が終わった後も記録が残っている: {string.Join(" | ", engine.Motions.Records.Select(r => $"{r.StartTick}:{r.From}->{r.To}/{r.Ticks}"))}");
    }

    [Fact]
    public void Consecutive_Moves_OfSameBlock_LeaveNoGhostSlideNode_AfterRecordsExpire()
    {
        var report = new LoadReport();
        var blocks = new BlockRegistry();
        var items = new ItemRegistry();
        var behaviors = new BehaviorRegistry();
        var animations = new AnimationRegistry();
        new ModLoader(blocks, items, report, behaviors, animations).LoadMods(RealModsRoot());
        Assert.True(behaviors.TryGet("base:piston", out var piston));

        var registry = new BlockRegistry();
        var facingShape = new BlockShape("piston", true, new Box(new Vec3(0, 0, 0), new Vec3(1, 1, 1)), Array.Empty<ShapeArm>());
        var pistonId = registry.Register(new BlockDefinition("base:piston", false, new Color32(130, 110, 80), "base:piston",
            Shape: facingShape, Movable: false));
        registry.Register(new BlockDefinition("base:piston_head", false, new Color32(130, 110, 80)));
        var stoneId = registry.Register(new BlockDefinition("base:stone", true, new Color32(128, 128, 128)));
        var lampAId = registry.Register(new BlockDefinition("test:lamp_a", true, new Color32(255, 255, 0), "test:lamp_a"));
        var lampBId = registry.Register(new BlockDefinition("test:lamp_b", true, new Color32(255, 255, 0), "test:lamp_b"));

        const int waitA = 3;
        var world = new World(registry);
        var chunk = new Chunk(new ChunkPos(0, 0));
        world.AddChunk(chunk);
        var active = new ActiveBehaviorSet();
        var engine = new BehaviorEngine(world, new Dictionary<ushort, BehaviorDefinition>
        {
            [pistonId] = piston,
            [lampAId] = DelayedLamp("test:lamp_a", waitA),
            [lampBId] = DelayedLamp("test:lamp_b", waitA + 1),
        }, active);

        // 石は S0 → S1 → S2 と続けて動く（PistonChainTests と同じ配置）
        var s0 = new WorldPos(8, 9, 7);
        var s1 = new WorldPos(8, 9, 6);
        var s2 = new WorldPos(7, 9, 6);
        var pistonA = new WorldPos(8, 9, 8);
        var pistonB = new WorldPos(9, 9, 6);

        world.SetBlock(pistonA, pistonId, Facing.North);
        world.SetBlock(pistonB, pistonId, Facing.West);
        world.SetBlock(new WorldPos(8, 9, 9), lampAId);
        world.SetBlock(new WorldPos(10, 9, 6), lampBId);
        world.SetBlock(s0, stoneId);
        active.Add(pistonA);
        active.Add(pistonB);
        active.Add(new WorldPos(8, 9, 9));
        active.Add(new WorldPos(10, 9, 6));

        // 観測した移動記録をすべて集める（期限切れ後の検査に使う）
        var observed = new List<MotionRecord>();
        void Observe()
        {
            foreach (var r in engine.Motions.Records)
                if (!observed.Contains(r)) observed.Add(r);
        }

        long? t0 = null;
        for (int i = 0; i < 200 && t0 is null; i++)
        {
            engine.Tick();
            Observe();
            foreach (var r in engine.Motions.Records)
                if (r.From == s0) t0 = r.StartTick;
        }
        Assert.True(t0 is not null, "1 つ目の押しの記録が作られなかった");

        // 最後の記録が期限切れになるまで進める（最大の Ticks + 余裕）
        long until = t0!.Value + 20;
        while (engine.TickCount < until)
        {
            engine.Tick();
            Observe();
        }

        // 前提: 2 回の移動が実際に起きた（同じ石が S0→S1 と S1→S2 を動いた）
        Assert.True(observed.Any(r => r.From == s0 && r.To == s1), "S0→S1 の移動が記録されなかった");
        Assert.True(observed.Any(r => r.From == s1 && r.To == s2), "S1→S2 の移動が記録されなかった");

        // 期限切れの記録は残らない
        Assert.True(engine.Motions.Records.Count == 0,
            $"期限切れの後も記録が残っている: {string.Join(" | ", engine.Motions.Records.Select(r => $"{r.StartTick}:{r.From}->{r.To}/{r.Ticks}"))}");

        // 描画の再構築が済んだ状態（MeshDirty を下ろす）にして、すべての記録のスライドノードが解放できること
        chunk.MeshDirty = false;
        foreach (var r in observed)
            Assert.True(r.CanReleaseSlideNode(world),
                $"期限切れの記録のスライドノードが解放できない（ゴーストになる）: {r.StartTick}:{r.From}->{r.To}/{r.Ticks}");
    }
}
