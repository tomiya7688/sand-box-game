using SandBox.Core;

namespace Core.Tests;

/// <summary>ランダムティック（#475 草の広がりと土への戻り、#350 葉の消滅）。実 mods/base の定義で確かめる。</summary>
public class Issue475RandomTickTests
{
    private static string RealModsRoot()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null && !File.Exists(Path.Combine(dir.FullName, "project.godot"))) dir = dir.Parent;
        return Path.Combine(dir!.FullName, "mods");
    }

    private sealed class Rig
    {
        public readonly BlockRegistry Blocks = new();
        public readonly World World;
        public readonly RandomTickEngine Ticks;

        public Rig(int seed = 1)
        {
            var report = new LoadReport();
            new ModLoader(Blocks, new ItemRegistry(), report, new BehaviorRegistry(), new AnimationRegistry()).LoadMods(RealModsRoot());
            Assert.Empty(report.Warnings);
            World = new World(Blocks);
            World.AddChunk(new Chunk(new ChunkPos(0, 0)));
            Ticks = new RandomTickEngine(World, Blocks, new Random(seed));
        }

        public ushort Id(string name) => Blocks.IdOf(name);
        public void Set(int x, int y, int z, string name) => World.SetBlock(new WorldPos(x, y, z), Id(name));
        public string At(int x, int y, int z) => Blocks.Get(World.GetBlock(new WorldPos(x, y, z))).Name;
        public void Repeat(WorldPos p, int n) { for (int i = 0; i < n; i++) Ticks.TickBlock(p); }
    }

    [Theory]
    [InlineData(1, 0, 0)]
    [InlineData(-1, 1, 1)]
    [InlineData(0, -3, 1)]
    public void Grass_SpreadsToUncoveredDirtNearby(int dx, int dy, int dz)
    {
        var rig = new Rig();
        rig.Set(5, 10, 5, "base:grass");
        rig.Set(5 + dx, 10 + dy, 5 + dz, "base:dirt");
        rig.Repeat(new WorldPos(5, 10, 5), 300);
        Assert.Equal("base:grass", rig.At(5 + dx, 10 + dy, 5 + dz));
    }

    [Theory]
    [InlineData("base:stone")]
    [InlineData("base:water")]
    public void Grass_DoesNotSpreadToCoveredDirt(string cover)
    {
        var rig = new Rig();
        rig.Set(5, 10, 5, "base:grass");
        rig.Set(6, 10, 5, "base:dirt");
        rig.Set(6, 11, 5, cover);
        rig.Repeat(new WorldPos(5, 10, 5), 300);
        Assert.Equal("base:dirt", rig.At(6, 10, 5));
    }

    [Theory]
    [InlineData("base:stone")]
    [InlineData("base:water")]
    public void CoveredGrass_TurnsIntoDirt(string cover)
    {
        var rig = new Rig();
        rig.Set(5, 10, 5, "base:grass");
        rig.Set(5, 11, 5, cover);
        Assert.True(rig.Ticks.TickBlock(new WorldPos(5, 10, 5)));
        Assert.Equal("base:dirt", rig.At(5, 10, 5));
    }

    [Fact]
    public void GrassUnderGlass_StaysGrass()
    {
        var rig = new Rig();
        rig.Set(5, 10, 5, "base:grass");
        rig.Set(5, 11, 5, "base:glass");
        rig.Repeat(new WorldPos(5, 10, 5), 20);
        Assert.Equal("base:grass", rig.At(5, 10, 5));
    }

    [Fact]
    public void Leaves_WithoutLog_Decay()
    {
        var rig = new Rig();
        rig.Set(5, 10, 5, "base:leaves");
        Assert.True(rig.Ticks.TickBlock(new WorldPos(5, 10, 5)));
        Assert.Equal("base:air", rig.At(5, 10, 5));
    }

    [Theory]
    [InlineData("base:oak_log", "base:leaves")]
    [InlineData("base:spruce_log", "base:spruce_leaves")]
    public void Leaves_ConnectedToLog_Stay_AndDecayAfterTheLogIsCut(string log, string leaves)
    {
        var rig = new Rig();
        rig.Set(2, 10, 5, log);
        for (int x = 3; x <= 8; x++) rig.Set(x, 10, 5, leaves); // 幹から 6 マスまで支える
        rig.Set(9, 10, 5, leaves);
        var far = new WorldPos(8, 10, 5);
        Assert.False(rig.Ticks.TickBlock(far));
        Assert.True(rig.Ticks.TickBlock(new WorldPos(9, 10, 5))); // 7 マス目は支えが届かない
        rig.World.SetBlock(new WorldPos(2, 10, 5), 0);
        Assert.True(rig.Ticks.TickBlock(far));
        Assert.Equal("base:air", rig.At(8, 10, 5));
    }

    [Fact]
    public void Leaves_NextToUnloadedChunk_AreKept()
    {
        var rig = new Rig();
        rig.Set(15, 10, 5, "base:leaves"); // 隣のチャンクに幹があるか分からない
        Assert.False(rig.Ticks.TickBlock(new WorldPos(15, 10, 5)));
        Assert.Equal("base:leaves", rig.At(15, 10, 5));
    }

    [Fact]
    public void Tick_SpreadsGrass_AndRepeatsWithTheSameRandom()
    {
        static List<string> Run()
        {
            var rig = new Rig(7);
            rig.Ticks.SamplesPerSection = 512;
            for (int x = 0; x < 8; x++) rig.Set(x, 10, 0, "base:dirt");
            rig.Set(0, 10, 0, "base:grass");
            for (int i = 0; i < 3000; i++) rig.Ticks.Tick();
            return Enumerable.Range(0, 8).Select(x => rig.At(x, 10, 0)).ToList();
        }
        var first = Run();
        Assert.All(first, n => Assert.Equal("base:grass", n));
        Assert.Equal(first, Run());
    }

    [Fact]
    public void Tick_LimitsSamplesAndChangesPerTick()
    {
        var rig = new Rig();
        for (int x = 0; x < 16; x++)
        for (int z = 0; z < 16; z++) rig.Set(x, 3, z, "base:leaves");
        rig.Set(0, 3, 0, "base:leaves");
        rig.Ticks.SamplesPerSection = 100000;
        rig.Ticks.MaxSamplesPerTick = 500;
        rig.Ticks.Tick();
        Assert.InRange(rig.Ticks.LastSampleCount, 1, 500);
        rig.Ticks.MaxSamplesPerTick = 100000;
        rig.Ticks.MaxChangesPerTick = 2;
        int before = Count(rig);
        for (int i = 0; i < 20; i++)
        {
            rig.Ticks.Tick();
            int after = Count(rig);
            Assert.InRange(before - after, 0, 2);
            before = after;
        }
        static int Count(Rig r)
        {
            int n = 0;
            for (int x = 1; x < 15; x++)
            for (int z = 1; z < 15; z++) if (r.At(x, 3, z) == "base:leaves") n++;
            return n;
        }
    }

    [Fact]
    public void Tick_CoversAllSectionsOverSeveralTicks_WhenOverBudget()
    {
        var rig = new Rig();
        rig.World.AddChunk(new Chunk(new ChunkPos(1, 0)));
        rig.Ticks.MaxSamplesPerTick = 3; // 1 tick に 1 区画
        var seen = 0;
        for (int i = 0; i < 32; i++) { rig.Ticks.Tick(); seen += rig.Ticks.LastSampleCount; }
        Assert.Equal(32 * 3, seen);
    }

    [Fact]
    public void Scheduler_RunsRandomTicks()
    {
        var rig = new Rig();
        var scheduler = new TickScheduler(rig.World, rig.Blocks, randomTicks: rig.Ticks);
        scheduler.Advance(0.05);
        Assert.Equal(16 * rig.Ticks.SamplesPerSection, rig.Ticks.LastSampleCount);
    }

    [Theory]
    [InlineData("""[{"replace":"base:air","spread":{"block":"base:air"}}]""")]
    [InlineData("""[{}]""")]
    [InlineData("""[{"replace":"base:air","when":{"colour":true}}]""")]
    [InlineData("""[{"replace":"base:air","when":{"disconnected":{"from":[],"distance":4}}}]""")]
    [InlineData("""[{"replace":"base:air","when":{"disconnected":{"from":["a:b"],"distance":99}}}]""")]
    [InlineData("""[{"spread":{"block":"a:b","horizontal":99}}]""")]
    [InlineData("""{"replace":"base:air"}""")]
    public void BadRandomTick_RejectsTheBlockWithAWarning(string rules)
    {
        var (blocks, report) = LoadOne(rules);
        Assert.False(blocks.TryIdOf("t:x", out _));
        Assert.Contains(report.Warnings, w => w.Contains("random_tick"));
    }

    [Fact]
    public void UnregisteredBlockInRule_Warns_AndTheRuleDoesNothing()
    {
        var (blocks, report) = LoadOne("""[{"replace":"base:air","when":{"disconnected":{"from":["t:nolog"],"distance":4}}}]""");
        Assert.Contains(report.Warnings, w => w.Contains("t:nolog"));
        var world = new World(blocks);
        world.AddChunk(new Chunk(new ChunkPos(0, 0)));
        world.SetBlock(new WorldPos(5, 10, 5), blocks.IdOf("t:x"));
        Assert.False(new RandomTickEngine(world, blocks, new Random(1)).TickBlock(new WorldPos(5, 10, 5)));
    }

    [Fact]
    public void Scenario_RandomTickSpeed_DefaultsToZero_AndIsRead()
    {
        const string Head = """{"name":"x","setup":{"player":[0,10,0],"yaw_degrees":0,"pitch_degrees":0,"blocks":[]""";
        var off = ScenarioJson.Parse(Head + """},"steps":[{"snap":"a","expect":[{"block_at":{"pos":[0,9,0],"block":"base:air"}}]}]}""", out var error);
        Assert.True(off is not null, error);
        var on = ScenarioJson.Parse(Head + ""","random_tick_speed":200},"steps":[{"snap":"a","expect":[{"block_at":{"pos":[0,9,0],"block":"base:air"}}]}]}""", out _);
        Assert.Equal(0, off!.Setup.RandomTickSpeed);
        Assert.Equal(200, on!.Setup.RandomTickSpeed);
    }

    private static (BlockRegistry, LoadReport) LoadOne(string rules)
    {
        var root = Directory.CreateTempSubdirectory().FullName;
        try
        {
            Directory.CreateDirectory(Path.Combine(root, "t", "blocks"));
            File.WriteAllText(Path.Combine(root, "t", "blocks", "x.json"),
                "{\"id\":\"t:x\",\"color\":[1,2,3],\"random_tick\":" + rules + "}");
            var blocks = new BlockRegistry();
            var report = new LoadReport();
            new ModLoader(blocks, new ItemRegistry(), report, new BehaviorRegistry(), new AnimationRegistry()).LoadMods(root);
            return (blocks, report);
        }
        finally { Directory.Delete(root, true); }
    }
}
