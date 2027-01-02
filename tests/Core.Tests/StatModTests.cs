using SandBox.Core;
using Xunit;

namespace Core.Tests;

/// <summary>
/// 数値（stat）を mods/&lt;ns&gt;/stats の JSON で定義して使う（Issue #310）。
/// 定義の値（初期値・最大・減少間隔・条件・復帰）、行動定義からの参照、保存、画面の文字列を確かめる。
/// </summary>
public sealed class StatModTests : IDisposable
{
    private static readonly WorldPos Spawn = new(8, 70, 8);
    private readonly string _root = Directory.CreateTempSubdirectory("stat-mod-").FullName;

    public void Dispose() => Directory.Delete(_root, true);

    private void Write(string relative, string json)
    {
        var path = Path.Combine(_root, relative);
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        File.WriteAllText(path, json);
    }

    private static (ModLoader Loader, LoadReport Report, BehaviorRegistry Behaviors) Load(string root)
    {
        var report = new LoadReport();
        var behaviors = new BehaviorRegistry();
        var loader = new ModLoader(new BlockRegistry(), new ItemRegistry(), report, behaviors);
        loader.LoadMods(root);
        return (loader, report, behaviors);
    }

    private static string RealModsRoot()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null && !File.Exists(Path.Combine(dir.FullName, "project.godot"))) dir = dir.Parent;
        Assert.NotNull(dir);
        return Path.Combine(dir!.FullName, "mods");
    }

    private const string Thirst =
        """{"id":"t:thirst","label":"渇き","max":30,"initial":25,"change":[{"every":10,"add":-2}]}""";

    [Fact]
    public void RealBase_DefinesHealthAndHunger_SameAsBuiltInFallback()
    {
        var (loader, report, _) = Load(RealModsRoot());

        Assert.Empty(report.Warnings);
        var builtIn = StatRegistry.BuiltIn();
        foreach (var name in new[] { "health", "hunger" })
        {
            Assert.True(loader.Stats.TryGet("base:" + name, out var json), name);
            Assert.True(builtIn.TryResolve(name, out var code), name);
            Assert.Equal((code.Label, code.Min, code.Max, code.Initial, code.RespawnAfter),
                (json.Label, json.Min, json.Max, json.Initial, json.RespawnAfter));
            Assert.Equal(code.Change.Select(Shape), json.Change.Select(Shape));
        }

        static (int, int, int?, int?) Shape(StatChange c)
            => (c.Every, c.Add, (c.When as StatCondition)?.AtLeast, (c.When as StatCondition)?.AtMost);
    }

    [Fact]
    public void ModStat_UsesJsonInitialMaxAndInterval()
    {
        Write("t/stats/thirst.json", Thirst);
        var (loader, report, _) = Load(_root);
        Assert.Empty(report.Warnings);

        var player = new PlayerState(Spawn, statDefs: loader.Stats);
        Assert.Equal(25, player.Stat("t:thirst"));

        for (var i = 0; i < 9; i++) player.AdvanceStatTicks(1);
        Assert.Equal(25, player.Stat("t:thirst"));
        player.AdvanceStatTicks(1);
        Assert.Equal(23, player.Stat("t:thirst"));

        player.AddStat("t:thirst", 100);
        Assert.Equal(30, player.Stat("t:thirst"));
    }

    [Fact]
    public void HungerInterval_ComesFromJson_NotFromCode()
    {
        Write("t/stats/hunger.json", """{"id":"t:hunger","max":20,"change":[{"every":5,"add":-1}]}""");
        var (loader, _, _) = Load(_root);
        var player = new PlayerState(Spawn, statDefs: loader.Stats);

        for (var i = 0; i < 10; i++) player.AdvanceStatTicks(1);

        Assert.Equal(18, player.Hunger);
    }

    [Fact]
    public void RealBase_ChangesMatchTheDesign()
    {
        var (loader, _, _) = Load(RealModsRoot());
        var player = new PlayerState(Spawn, statDefs: loader.Stats);

        for (var i = 0; i < 1200; i++) player.AdvanceStatTicks(1);
        Assert.Equal(19, player.Hunger);

        // 空腹 0 の間は 80 ティックごとに体力 -1
        player.ReduceHunger(20);
        for (var i = 0; i < 80; i++) player.AdvanceStatTicks(1);
        Assert.Equal(19, player.Health);

        // 空腹 18 以上の間は 80 ティックごとに体力 +1
        player.RestoreHunger(20);
        for (var i = 0; i < 80; i++) player.AdvanceStatTicks(1);
        Assert.Equal(20, player.Health);
    }

    [Fact]
    public void DepletedStatWithRespawn_RespawnsAfterJsonTicks()
    {
        Write("t/stats/air.json", """{"id":"t:air","max":10,"change":[{"every":1,"add":-5}],"at_min":{"respawn":{"after":3}}}""");
        var (loader, _, _) = Load(_root);
        var player = new PlayerState(Spawn, statDefs: loader.Stats);

        player.AdvanceStatTicks(1);
        player.AdvanceStatTicks(1);
        Assert.True(player.IsDead);
        Assert.Equal(3, player.RespawnCountdown);
        for (var i = 0; i < 3; i++) player.TickRespawn();

        Assert.False(player.IsDead);
        Assert.Equal(10, player.Stat("t:air"));
    }

    [Theory]
    [InlineData("""{"id":"t:a","max":0}""")]
    [InlineData("""{"id":"t:a","max":10,"initial":11}""")]
    [InlineData("""{"id":"t:a"}""")]
    [InlineData("""{"id":"t:a","max":10,"change":[{"every":0,"add":1}]}""")]
    [InlineData("""{"id":"t:a","max":10,"change":[{"every":1,"add":0}]}""")]
    [InlineData("""{"id":"t:a","max":10,"at_min":{"respawn":{"after":0}}}""")]
    [InlineData("""{"id":"t:a","max":10,"typo":1}""")]
    [InlineData("""{"id":"t:a","max":10,"max":20}""")]
    [InlineData("""{"id":"t:a","max":10,"change":[{"every":1,"add":1,"when":{"timer":1}}]}""")]
    public void InvalidStat_IsRejectedWithFileName(string json)
    {
        Write("t/stats/bad.json", json);

        var (loader, report, _) = Load(_root);

        Assert.Empty(loader.Stats.All);
        Assert.Contains("bad.json", Assert.Single(report.Warnings));
    }

    [Fact]
    public void DuplicateStatId_KeepsFirstAndWarns()
    {
        Write("t/stats/a.json", """{"id":"t:a","max":20}""");
        Write("t/stats/b.json", """{"id":"t:a","max":10}""");

        var (loader, report, _) = Load(_root);

        Assert.True(loader.Stats.TryGet("t:a", out var def));
        Assert.Equal(20, def.Max);
        var warning = Assert.Single(report.Warnings);
        Assert.Contains("b.json", warning);
        Assert.Contains("t:a", warning);
    }

    [Fact]
    public void ChangeWhenUnknownStat_DropsOnlyThatChange()
    {
        Write("t/stats/a.json",
            """{"id":"t:a","max":20,"change":[{"every":1,"add":-1,"when":{"stat":{"id":"t:none","at_least":1}}},{"every":2,"add":-1}]}""");

        var (loader, report, _) = Load(_root);

        Assert.True(loader.Stats.TryGet("t:a", out var def));
        Assert.Equal(2, Assert.Single(def.Change).Every);
        Assert.Contains("t:none", Assert.Single(report.Warnings));
    }

    [Fact]
    public void Behavior_CanReadAndChangeAModStat()
    {
        Write("t/stats/thirst.json", Thirst);
        Write("t/behaviors/water.json",
            """
            {"id":"t:water","initial":"idle","states":{
              "idle":{"transitions":[{"when":{"all":[{"player_interact":true},{"stat_below":{"t:thirst":30}}]},"to":"drink"}]},
              "drink":{"on_enter":[{"stat":{"id":"t:thirst","add":4}}],"transitions":[{"when":{"timer":1},"to":"idle"}]}}}
            """);
        var (loader, report, behaviors) = Load(_root);
        Assert.DoesNotContain(report.Warnings, w => w.Contains("stat"));
        Assert.True(behaviors.TryGet("t:water", out var def));

        var registry = new BlockRegistry();
        var world = new World(registry);
        world.AddChunk(new Chunk(new ChunkPos(0, 0)));
        var block = registry.Register(new BlockDefinition("t:water", true, new Color32(1, 2, 3), "t:water"));
        var active = new ActiveBehaviorSet();
        var engine = new BehaviorEngine(world, new Dictionary<ushort, BehaviorDefinition> { [block] = def! }, active, seed: 0);
        var pos = new WorldPos(4, 10, 4);
        world.SetBlock(pos, block);
        active.Add(pos);
        var player = new PlayerState(Spawn, statDefs: loader.Stats);

        engine.Interact(pos, player);
        engine.Tick();

        Assert.Equal(29, player.Stat("t:thirst"));
    }

    [Theory]
    [InlineData("""[{"stat":{"id":"t:none","add":1}}]""", "true")]
    [InlineData("""[{"stat":{"id":"t:thirst","add":0}}]""", "true")]
    [InlineData("[]", """{"stat_below":{"t:none":1}}""")]
    public void Behavior_WithUnknownStatOrZeroAdd_IsRejected(string effects, string condition)
    {
        Write("t/stats/thirst.json", Thirst);
        var when = condition == "true" ? """{"player_interact":true}""" : condition;
        Write("t/behaviors/x.json",
            "{\"id\":\"t:x\",\"initial\":\"a\",\"states\":{\"a\":{\"transitions\":[{\"when\":" + when + ",\"to\":\"b\"}]},"
            + "\"b\":{\"on_enter\":" + effects + "}}}");

        var (_, report, behaviors) = Load(_root);

        Assert.False(behaviors.TryGet("t:x", out _));
        Assert.Contains(report.Warnings, w => w.Contains("x.json"));
    }

    [Fact]
    public void RealBaseBread_RestoresTheHungerDefinedInJson()
    {
        var registry = new BlockRegistry();
        var items = new ItemRegistry();
        var report = new LoadReport();
        var behaviors = new BehaviorRegistry();
        var loader = new ModLoader(registry, items, report, behaviors);
        loader.LoadMods(RealModsRoot());
        Assert.True(behaviors.TryGet("base:bread", out var def));

        var world = new World(registry);
        world.AddChunk(new Chunk(new ChunkPos(0, 0)));
        var block = registry.Register(new BlockDefinition("t:table", true, new Color32(1, 2, 3), "base:bread"));
        var active = new ActiveBehaviorSet();
        var engine = new BehaviorEngine(world, new Dictionary<ushort, BehaviorDefinition> { [block] = def! }, active, seed: 0, items);
        var pos = new WorldPos(4, 10, 4);
        world.SetBlock(pos, block);
        active.Add(pos);
        var player = new PlayerState(Spawn, new Dictionary<string, int> { ["base:bread"] = 1 }, loader.Stats, hunger: 10);

        engine.Interact(pos, player);
        engine.Tick();

        Assert.Equal(15, player.Hunger);
        Assert.Equal(0, player.Count("base:bread"));
    }

    [Fact]
    public void Save_RoundTripsModStats_AndOldFileStillLoads()
    {
        Write("t/stats/thirst.json", Thirst);
        var (loader, _, _) = Load(_root);
        var player = new PlayerState(Spawn, statDefs: loader.Stats);
        player.AddStat("t:thirst", -10);

        // 体力と空腹の定義が無いので、旧の欄には書かない
        Assert.Null(player.HealthToSave);
        Assert.Null(player.HungerToSave);
        var path = Path.Combine(_root, "world.json");
        var info = new WorldInfo(1, 0, 0, 0, 0, Stats: player.ExtraStatsToSave);
        WorldInfoStore.Save(path, info);
        var loaded = WorldInfoStore.Load(path);
        Assert.Equal(WorldInfoLoadStatus.Ok, loaded.Status);
        var restored = new PlayerState(Spawn, statDefs: loader.Stats, savedStats: loaded.Info!.Stats);
        Assert.Equal(15, restored.Stat("t:thirst"));

        // Stats 欄の無い旧い保存
        File.WriteAllText(path,
            """{"Seed":1,"PlayerX":0,"PlayerY":0,"PlayerZ":0,"TickCount":0,"Health":7,"Hunger":3}""");
        var old = WorldInfoStore.Load(path);
        Assert.Equal(WorldInfoLoadStatus.Ok, old.Status);
        Assert.Null(old.Info!.Stats);
        var (real, _, _) = Load(RealModsRoot());
        var oldPlayer = new PlayerState(Spawn, statDefs: real.Stats, health: old.Info.Health, hunger: old.Info.Hunger);
        Assert.Equal((7, 3), (oldPlayer.Health, oldPlayer.Hunger));
        Assert.Equal((7, 3), (oldPlayer.HealthToSave!.Value, oldPlayer.HungerToSave!.Value));
        Assert.Null(oldPlayer.ExtraStatsToSave);
    }

    [Fact]
    public void Save_KeepsHungerAndStats_WhenDefinitionsAreMissing()
    {
        var path = Path.Combine(_root, "world.json");
        File.WriteAllText(path,
            """{"Seed":1,"PlayerX":0,"PlayerY":0,"PlayerZ":0,"TickCount":0,"Hunger":3,"Stats":{"t:gone":4}}""");

        WorldInfoStore.Save(path, new WorldInfo(1, 0, 0, 0, 0));

        var info = WorldInfoStore.Load(path).Info!;
        Assert.Equal(3, info.Hunger);
        Assert.Equal(4, info.Stats!["t:gone"]);
    }

    [Fact]
    public void StatText_ShowsLabelsInIdOrder_AndDeath()
    {
        var (loader, _, _) = Load(RealModsRoot());
        var player = new PlayerState(Spawn, statDefs: loader.Stats);

        Assert.Equal("体力 20/20  空腹 20/20", StatText.Line(player));

        player.ReduceHealth(20);
        Assert.Equal("体力 0/20  空腹 20/20（倒れた。まもなく復帰）", StatText.Line(player));

        Assert.Equal("", StatText.Line(new PlayerState(Spawn, statDefs: new StatRegistry())));
    }

    [Fact]
    public void Main_UsesLoadedStats_ForStateTickSaveAndHud()
    {
        var dir = new DirectoryInfo(RealModsRoot()).Parent!.FullName;
        var main = File.ReadAllText(Path.Combine(dir, "src", "Godot", "Main.cs"));

        Assert.Contains("statDefs: loader.Stats", main);
        Assert.Contains("savedStats: load.Info?.Stats", main);
        Assert.Contains("GameProgress.Advance(_ticks, delta, _playerState, _dayCycle)", main);
        Assert.Contains("Health: _playerState?.HealthToSave", main);
        Assert.Contains("Hunger: _playerState?.HungerToSave", main);
        Assert.Contains("Stats: _playerState?.ExtraStatsToSave", main);
        Assert.Contains("SetStatLine(StatText.Line(", main);
    }
}
