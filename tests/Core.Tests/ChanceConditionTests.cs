using SandBox.Core;

namespace Core.Tests;

// chance 条件: 1 ティックごとに確率 p で真になる。乱数は System.Random を使わず、worldSeed・modSeed（定義 ID）・位置・ティック番号・salt のハッシュで決める（DSL 第2段階 §2）。
public class ChanceConditionTests : IDisposable
{
    private readonly string _tmp = Path.Combine(Path.GetTempPath(), "chance_" + Guid.NewGuid().ToString("N"));

    public void Dispose()
    {
        if (Directory.Exists(_tmp)) Directory.Delete(_tmp, true);
    }

    // 状態 a と b が互いに chance 0.5 で切り替わる。1 ティックに 1 回だけ条件を評価するので、状態が変わった回数 = 真になった回数。
    private const string FlipJson =
        "{\"id\":\"t:flip\",\"initial\":\"a\",\"states\":{" +
        "\"a\":{\"transitions\":[{\"to\":\"b\",\"when\":{\"chance\":{\"num\":1,\"den\":2}}}]}," +
        "\"b\":{\"transitions\":[{\"to\":\"a\",\"when\":{\"chance\":{\"num\":1,\"den\":2}}}]}}}";

    private (LoadReport Report, BehaviorRegistry Registry) Load(string json)
    {
        var dir = Path.Combine(_tmp, "t", "behaviors");
        Directory.CreateDirectory(dir);
        File.WriteAllText(Path.Combine(dir, "flip.json"), json);
        var report = new LoadReport();
        var reg = new BehaviorRegistry();
        new ModLoader(new BlockRegistry(), new ItemRegistry(), report, reg).LoadMods(_tmp);
        return (report, reg);
    }

    private BehaviorDefinition LoadFlip()
    {
        var (report, reg) = Load(FlipJson);
        Assert.Empty(report.Warnings);
        Assert.Equal(1, reg.Count);
        return reg.Get("t:flip");
    }

    // 同じ seed・同じ定義なら、毎ティックの状態名の列（ticks 個）は同じになる
    private static List<string> Trace(BehaviorDefinition def, long seed, int ticks)
    {
        var registry = new BlockRegistry();
        var world = new World(registry);
        world.AddChunk(new Chunk(new ChunkPos(0, 0)));
        var shape = new BlockShape("g", true, new Box(new Vec3(0, 0, 0), new Vec3(1, 1, 1)), Array.Empty<ShapeArm>());
        var id = registry.Register(new BlockDefinition(def.Id + "_block", true, new Color32(128, 128, 128), def.Id, shape));
        var active = new ActiveBehaviorSet();
        var engine = new BehaviorEngine(world, new Dictionary<ushort, BehaviorDefinition> { [id] = def }, active, seed);
        var pos = new WorldPos(5, 5, 5);
        world.SetBlock(pos, id, Facing.North);
        active.Add(pos);

        var states = new List<string>(ticks);
        for (var i = 0; i < ticks; i++)
        {
            engine.Tick();
            states.Add(engine.CurrentStateName(pos)!);
        }
        return states;
    }

    private static int CountFlips(IReadOnlyList<string> states)
    {
        var prev = "a";
        var flips = 0;
        foreach (var s in states)
        {
            if (s != prev) flips++;
            prev = s;
        }
        return flips;
    }

    [Fact]
    public void Chance_HalfProbability_TrueAboutHalfOf1000Ticks()
    {
        var states = Trace(LoadFlip(), 42, 1000);
        var trues = CountFlips(states);
        Assert.InRange(trues, 400, 600);
    }

    [Fact]
    public void Chance_SameSeed_GivesSameSequenceTwice()
    {
        var def = LoadFlip();
        var first = Trace(def, 42, 1000);
        var second = Trace(def, 42, 1000);
        Assert.Equal(first, second);
    }

    [Fact]
    public void Chance_DifferentSeed_GivesDifferentSequence()
    {
        var def = LoadFlip();
        Assert.NotEqual(Trace(def, 42, 1000), Trace(def, 43, 1000));
    }

    // 毎ティック状態を a に戻し、条件 when がそのティックに真になったかを 1000 ティック分返す
    private List<bool> Evaluate(string when, long seed = 42, long startTick = 0, int x = 5, int ticks = 1000)
    {
        var (report, reg) = Load(
            "{\"id\":\"t:flip\",\"initial\":\"a\",\"states\":{" +
            "\"a\":{\"transitions\":[{\"to\":\"b\",\"when\":" + when + "}]},\"b\":{}}}");
        Assert.Empty(report.Warnings);
        var def = reg.Get("t:flip");
        var registry = new BlockRegistry();
        var world = new World(registry);
        var chunk = new Chunk(new ChunkPos(0, 0));
        world.AddChunk(chunk);
        var shape = new BlockShape("g", true, new Box(new Vec3(0, 0, 0), new Vec3(1, 1, 1)), Array.Empty<ShapeArm>());
        var id = registry.Register(new BlockDefinition("t:block", true, new Color32(128, 128, 128), def.Id, shape));
        var active = new ActiveBehaviorSet();
        var engine = new BehaviorEngine(world, new Dictionary<ushort, BehaviorDefinition> { [id] = def }, active, seed);
        var scheduler = new TickScheduler(world, registry, startTick: startTick, engine: engine);
        var pos = new WorldPos(x, 5, 5);
        world.SetBlock(pos, id, Facing.North);
        active.Add(pos);

        var results = new List<bool>(ticks);
        for (var i = 0; i < ticks; i++)
        {
            chunk.SetBehaviorState(pos.LocalX, pos.Y, pos.LocalZ, new BlockBehaviorState("a", 0, false, 0));
            scheduler.Advance(0.05000001);
            Assert.Equal(startTick + i + 1, scheduler.TickCount);
            results.Add(engine.CurrentStateName(pos) == "b");
        }
        return results;
    }

    private const string Half = "{\"chance\":{\"num\":1,\"den\":2}}";

    [Fact]
    public void Chance_TwoConditionsSamePositionAndTick_AreIndependent()
    {
        var both = Evaluate("{\"all\":[" + Half + "," + Half + "]}");
        Assert.InRange(both.Count(b => b), 180, 320);
    }

    [Fact]
    public void Chance_SecondBranch_CanBeChosenWhenFirstFails()
    {
        var secondOnly = Evaluate("{\"all\":[{\"not\":" + Half + "}," + Half + "]}");
        Assert.InRange(secondOnly.Count(b => b), 180, 320);
    }

    [Fact]
    public void Chance_SamePositionAndWorldTick_GivesSameResultAfterReload()
    {
        var whole = Evaluate(Half);
        var reloaded = Evaluate(Half, startTick: 600, ticks: 400);
        Assert.Equal(whole.Skip(600), reloaded);
    }

    [Fact]
    public void Chance_DifferentWorldTick_GivesDifferentResult()
    {
        Assert.NotEqual(Evaluate(Half), Evaluate(Half, startTick: 5000));
    }

    [Fact]
    public void Engine_SeedParameter_HasNoDefaultValue()
    {
        var ctor = Assert.Single(typeof(BehaviorEngine).GetConstructors());
        var seed = Assert.Single(ctor.GetParameters(), p => p.Name == "seed");
        Assert.False(seed.HasDefaultValue);
    }

    // 値が変わると、保存済みワールドの確率の結果が変わる（期待値はハッシュの式を別に計算して求めた）
    [Fact]
    public void ModSeed_IsFnv1a64OfDefinitionId()
    {
        Assert.Equal(0x93b27101fa1f20c8UL, BehaviorEngine.ModSeed("t:flip"));
    }

    [Fact]
    public void ChanceHash_KnownInput_GivesFixedValue()
    {
        var modSeed = BehaviorEngine.ModSeed("t:flip");
        Assert.Equal(2907689133u, BehaviorEngine.ChanceHash(42, modSeed, new WorldPos(-3, 64, 17), 1000, 2));
    }

    [Fact]
    public void ChanceHash_DifferentSaltOrModSeed_GivesIndependentValues()
    {
        var pos = new WorldPos(1, 2, 3);
        var a = BehaviorEngine.ModSeed("t:a");
        var b = BehaviorEngine.ModSeed("t:b");
        // 1000 ティックで偶奇が一致するのは半分前後（片方が他方の写しや反転ではない）
        int Same(Func<long, uint> x, Func<long, uint> y) => Enumerable.Range(0, 1000).Count(t => x(t) % 2 == y(t) % 2);
        Assert.InRange(Same(t => BehaviorEngine.ChanceHash(42, a, pos, t, 0), t => BehaviorEngine.ChanceHash(42, a, pos, t, 1)), 400, 600);
        Assert.InRange(Same(t => BehaviorEngine.ChanceHash(42, a, pos, t, 0), t => BehaviorEngine.ChanceHash(42, b, pos, t, 0)), 400, 600);
    }

    // r % den < num。den が 2 の冪でないときも割合が合う
    [Fact]
    public void Chance_OneFifth_TrueAboutOneFifthOf1000Ticks()
    {
        var results = Evaluate("{\"chance\":{\"num\":1,\"den\":5}}");
        Assert.InRange(results.Count(x => x), 150, 250);
    }

    [Fact]
    public void Chance_DifferentPosition_GivesDifferentResult()
    {
        Assert.NotEqual(Evaluate(Half, x: 5), Evaluate(Half, x: 6));
    }

    [Theory]
    [InlineData(0, 1, 0)]
    [InlineData(1, 1, 1000)]
    [InlineData(0, 1000000, 0)]
    [InlineData(1000000, 1000000, 1000)]
    public void Chance_ZeroNeverTrue_OneAlwaysTrue(int num, int den, int expected)
    {
        var results = Evaluate("{\"chance\":{\"num\":" + num + ",\"den\":" + den + "}}");
        Assert.Equal(expected, results.Count(b => b));
    }

    [Theory]
    [InlineData("0.5")]
    [InlineData("1")]
    [InlineData("\"1/2\"")]
    [InlineData("true")]
    [InlineData("{}")]
    [InlineData("{\"num\":1}")]
    [InlineData("{\"den\":2}")]
    [InlineData("{\"num\":1,\"den\":0}")]
    [InlineData("{\"num\":0,\"den\":1000001}")]
    [InlineData("{\"num\":-1,\"den\":2}")]
    [InlineData("{\"num\":3,\"den\":2}")]
    [InlineData("{\"num\":0.5,\"den\":2}")]
    [InlineData("{\"num\":\"1\",\"den\":2}")]
    [InlineData("{\"num\":1,\"den\":2,\"x\":1}")]
    public void Chance_NotNumDenInRange_DropsDefinitionWithPath(string value)
    {
        var json =
            "{\"id\":\"t:flip\",\"initial\":\"a\",\"states\":{" +
            "\"a\":{\"transitions\":[{\"to\":\"a\",\"when\":{\"chance\":" + value + "}}]}}}";
        var (report, reg) = Load(json);
        var warning = Assert.Single(report.Warnings);
        Assert.Contains("when.chance", warning);
        Assert.Equal(0, reg.Count);
    }
}
