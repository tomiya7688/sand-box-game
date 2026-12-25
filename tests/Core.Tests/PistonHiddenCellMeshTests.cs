using SandBox.Core;
using Xunit;

namespace Core.Tests;

/// <summary>
/// #7 の検査: 押しの連鎖の最中、生きている記録の移動先（To）を隠しセルとしてメッシュを作ると、
/// そのマスを空気として作ったのと同じメッシュになること（隠しセルは空気と同じ扱い）。
/// PistonChainTests と同じ配置・同じ押しを使い、描画側（Main の RefreshHiddenCells と同じ集合）の前提を Core で検査する。
/// </summary>
public class PistonHiddenCellMeshTests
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
    public void Chain_LiveMoveTargets_HiddenInMesh_EquivalentToAir()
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
        }, active, seed: 0);

        var s0 = new WorldPos(8, 9, 7);
        var s1 = new WorldPos(8, 9, 6);
        var s2 = new WorldPos(7, 9, 6);

        world.SetBlock(new WorldPos(8, 9, 8), pistonId, Facing.North);
        world.SetBlock(new WorldPos(9, 9, 6), pistonId, Facing.West);
        world.SetBlock(new WorldPos(8, 9, 9), lampAId);
        world.SetBlock(new WorldPos(10, 9, 6), lampBId);
        world.SetBlock(s0, stoneId);
        active.Add(new WorldPos(8, 9, 8));
        active.Add(new WorldPos(9, 9, 6));
        active.Add(new WorldPos(8, 9, 9));
        active.Add(new WorldPos(10, 9, 6));

        // 押しの連鎖（PistonChainTests と同じ）を t0 から t0+4 まで進め、各ティックで検査する
        long? t0 = null;
        for (int i = 0; i < 200 && t0 is null; i++)
        {
            engine.Tick();
            foreach (var r in engine.Motions.Records)
                if (r.From == s0) t0 = r.StartTick;
        }
        Assert.True(t0 is not null, "1 つ目の押しの記録が作られなかった");
        long start = t0!.Value;

        int checkedTicks = 0;
        int checkedWithHidden = 0;
        do
        {
            // 描画と同じ集合: 生きている記録の To（アニメーションしないブロックのみ）
            var hidden = new HashSet<WorldPos>();
            foreach (var r in engine.Motions.Records)
                hidden.Add(r.To);

            if (hidden.Count > 0)
            {
                checkedWithHidden++;
                string where = $"tick={engine.TickCount} (t0={start}) hidden={string.Join(",", hidden)}";

                // 隠しセルのメッシュ = その石を空気にしたときのメッシュ
                var hiddenMesh = new ChunkMesher().Build(world, new ChunkPos(0, 0), registry, new HashSet<ushort>(), hidden);

                var saved = hidden.Select(p => (p, world.GetBlock(p))).ToArray();
                foreach (var (p, _) in saved) world.SetBlock(p, 0);
                var airMesh = new ChunkMesher().Build(world, new ChunkPos(0, 0), registry, new HashSet<ushort>(), new HashSet<WorldPos>());
                foreach (var (p, id) in saved) world.SetBlock(p, id);

                Assert.Equal(airMesh.Vertices, hiddenMesh.Vertices);
                Assert.Equal(airMesh.Indices, hiddenMesh.Indices);
                Assert.Equal(airMesh.Normals, hiddenMesh.Normals);
                Assert.Equal(airMesh.Colors, hiddenMesh.Colors);
                Assert.True(airMesh.Vertices.Count > 0, $"{where}: 空気にしたメッシュが空（検査にならない）");
            }

            checkedTicks++;
            engine.Tick();
        } while (engine.TickCount < start + 4);

        Assert.True(checkedWithHidden >= 2, $"隠しセルのあるティックが {checkedWithHidden} 回しかない（checked={checkedTicks}）");
    }
}
