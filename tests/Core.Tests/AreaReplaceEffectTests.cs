using SandBox.Core;
using Xunit;

namespace Core.Tests;

// 作用 area_replace（半径内のブロックの置き換え）。ID はこのテスト専用の架空のもの。
public class AreaReplaceEffectTests
{
    private const string Target = "zz:target";
    private static readonly WorldPos Origin = new(4, 10, 4);

    // idle -(timer 1)-> done(on_enter)
    private static string Machine(string onEnter) =>
        "{\"id\":\"zz:m\",\"initial\":\"idle\",\"states\":{"
        + "\"idle\":{\"transitions\":[{\"when\":{\"timer\":1},\"to\":\"done\"}]},"
        + "\"done\":{\"on_enter\":[" + onEnter + "]}}}";

    private static string Area(int radius, string block) =>
        "{\"area_replace\":{\"radius\":" + radius + ",\"block\":\"" + block + "\"}}";

    private sealed class Rig
    {
        public World World { get; }
        public EffectPlanner Planner { get; }
        public ushort Stone { get; }
        public ushort Target { get; }

        public Rig()
        {
            var registry = new BlockRegistry();
            Stone = registry.Register(new BlockDefinition("test:stone", true, new Color32(128, 128, 128)));
            Target = registry.Register(new BlockDefinition(AreaReplaceEffectTests.Target, true, new Color32(4, 5, 6)));
            World = new World(registry);
            World.AddChunk(new Chunk(new ChunkPos(0, 0)));
            Planner = new EffectPlanner(World);
        }
    }

    private static IEnumerable<WorldPos> Inside(WorldPos o, int radius)
    {
        for (var dx = -radius; dx <= radius; dx++)
        for (var dy = -radius; dy <= radius; dy++)
        for (var dz = -radius; dz <= radius; dz++)
            if (dx * dx + dy * dy + dz * dz <= radius * radius)
                yield return new WorldPos(o.X + dx, o.Y + dy, o.Z + dz);
    }

    [Theory]
    [InlineData(1)]
    [InlineData(2)]
    [InlineData(4)]
    public void AreaReplace_RadiusInRange_Parses(int radius)
    {
        var def = BehaviorJson.Parse(Machine(Area(radius, Target)), out var error);
        Assert.True(def is not null, error);
        Assert.Equal(new StateEffect[] { new AreaReplaceEffect(radius, Target) }, def!.States["done"].OnEnter);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(5)]
    [InlineData(-1)]
    public void AreaReplace_RadiusOutOfRange_IsRejected(int radius)
    {
        var def = BehaviorJson.Parse(Machine(Area(radius, Target)), out var error);
        Assert.Null(def);
        Assert.Contains("radius", error);
    }

    [Fact]
    public void AreaReplace_UnknownKey_IsRejected()
    {
        var def = BehaviorJson.Parse(Machine("{\"area_replace\":{\"radius\":1,\"block\":\"" + Target + "\",\"x\":1}}"), out var error);
        Assert.Null(def);
        Assert.Contains("x", error);
    }

    [Fact]
    public void AreaReplace_ReplacesCellsInsideRadiusOnly()
    {
        var r = new Rig();
        const int radius = 2;
        foreach (var p in Inside(Origin, radius + 2)) r.World.SetBlock(p, r.Stone);

        var plan = r.Planner.TryPlan(Origin, new StateEffect[] { new AreaReplaceEffect(radius, Target) });

        Assert.NotNull(plan);
        var placed = plan!.Cast<PlaceEdit>().Select(e => e.Pos).ToHashSet();
        var expected = Inside(Origin, radius).ToHashSet();
        Assert.Equal(expected.Count, placed.Count);
        Assert.True(expected.SetEquals(placed));
        Assert.Contains(Origin, placed);
        Assert.All(plan.Cast<PlaceEdit>(), e => Assert.Equal(r.Target, e.BlockId));
    }

    [Fact]
    public void AreaReplace_BaseAir_ClearsCellsInsideRadius()
    {
        var registry = new BlockRegistry();
        var stone = registry.Register(new BlockDefinition("test:stone", true, new Color32(128, 128, 128)));
        var world = new World(registry);
        world.AddChunk(new Chunk(new ChunkPos(0, 0)));
        foreach (var p in Inside(Origin, 1)) world.SetBlock(p, stone);

        var plan = new EffectPlanner(world).TryPlan(Origin, new StateEffect[] { new AreaReplaceEffect(1, "base:air") });

        Assert.NotNull(plan);
        Assert.All(plan!.Cast<PlaceEdit>(), e => Assert.Equal((ushort)0, e.BlockId));
        Assert.Equal(Inside(Origin, 1).Count(), plan.Count);
    }

    [Fact]
    public void AreaReplace_LockedFloorCells_AreSkipped()
    {
        var r = new Rig();
        r.World.ProtectFloor = true;
        // 原点は y=1、半径 2 の中には y=0 の床マスが含まれる。床には非空気のブロックを置く
        var origin = new WorldPos(4, 1, 4);
        foreach (var p in Inside(origin, 2).Where(p => p.Y >= 0)) r.World.SetBlock(p, r.Stone);

        var plan = r.Planner.TryPlan(origin, new StateEffect[] { new AreaReplaceEffect(2, Target) });

        Assert.NotNull(plan);
        var placed = plan!.Cast<PlaceEdit>().Select(e => e.Pos).ToHashSet();
        Assert.DoesNotContain(placed, p => p.Y == 0);
        Assert.Equal(Inside(origin, 2).Count(p => p.Y >= 1), placed.Count);
        // 床の中身は変わらない（置換の計画に入っていない）
        Assert.Equal(r.Stone, r.World.GetBlock(new WorldPos(4, 0, 4)));
    }

    // replace の ReplaceEffect_UnknownBlock_WarnsAndIsDropped と同じ扱い（警告 1 件・作用を捨てる）
    [Fact]
    public void AreaReplace_UnknownBlock_WarnsAndIsDropped()
    {
        var tmp = Path.Combine(Path.GetTempPath(), "area_replace_" + Guid.NewGuid().ToString("N"));
        try
        {
            var dir = Path.Combine(tmp, "m", "behaviors");
            Directory.CreateDirectory(dir);
            File.WriteAllText(Path.Combine(dir, "d.json"),
                "{ \"id\": \"m:d\", \"initial\": \"idle\", \"states\": {"
                + " \"idle\": { \"transitions\": [{ \"when\": { \"timer\": 1 }, \"to\": \"done\" }] },"
                + " \"done\": { \"on_enter\": [ " + Area(1, "t:nope") + " ] } } }");
            var report = new LoadReport();
            var behaviors = new BehaviorRegistry();
            new ModLoader(new BlockRegistry(), new ItemRegistry(), report, behaviors, new AnimationRegistry()).LoadMods(tmp);

            var w = Assert.Single(report.Warnings);
            Assert.Contains("states.done.on_enter[0].area_replace.block", w);
            Assert.Contains("t:nope", w);
            Assert.True(behaviors.TryGet("m:d", out var def));
            Assert.Empty(def!.States["done"].OnEnter);
        }
        finally
        {
            if (Directory.Exists(tmp)) Directory.Delete(tmp, true);
        }
    }
}
