using SandBox.Core;
using Xunit;

namespace Core.Tests;

// 作用 replace（ブロックの置き換え）。ID はこのテスト専用の架空のもの。
public class ReplaceEffectTests : IDisposable
{
    private const string Target = "zz:target";
    private static readonly WorldPos P = new(4, 10, 4);

    private readonly string _tmp = Path.Combine(Path.GetTempPath(), "replace_" + Guid.NewGuid().ToString("N"));

    public void Dispose()
    {
        if (Directory.Exists(_tmp)) Directory.Delete(_tmp, true);
    }

    // idle -(timer 1)-> done(on_enter)
    private static string Machine(string onEnter) =>
        "{\"id\":\"zz:m\",\"initial\":\"idle\",\"states\":{"
        + "\"idle\":{\"transitions\":[{\"when\":{\"timer\":1},\"to\":\"done\"}]},"
        + "\"done\":{\"on_enter\":[" + onEnter + "]}}}";

    private static string Replace(string block) => "{\"replace\":{\"block\":\"" + block + "\"}}";

    private void Write(string mod, string kind, string file, string json)
    {
        var dir = Path.Combine(_tmp, mod, kind);
        Directory.CreateDirectory(dir);
        File.WriteAllText(Path.Combine(dir, file), json);
    }

    [Fact]
    public void ReplaceEffect_ParsesBlock()
    {
        var def = BehaviorJson.Parse(Machine(Replace(Target)), out var error);
        Assert.True(def is not null, error);
        Assert.Equal(new StateEffect[] { new ReplaceEffect(Target) }, def!.States["done"].OnEnter);
    }

    [Fact]
    public void ReplaceEffect_UnknownBlock_WarnsAndIsDropped()
    {
        Write("m", "behaviors", "d.json",
            "{ \"id\": \"m:d\", \"initial\": \"idle\", \"states\": {"
            + " \"idle\": { \"transitions\": [{ \"when\": { \"timer\": 1 }, \"to\": \"done\" }] },"
            + " \"done\": { \"on_enter\": [ " + Replace("t:nope") + " ] } } }");
        var report = new LoadReport();
        var behaviors = new BehaviorRegistry();
        new ModLoader(new BlockRegistry(), new ItemRegistry(), report, behaviors, new AnimationRegistry()).LoadMods(_tmp);

        var w = Assert.Single(report.Warnings);
        Assert.Contains("states.done.on_enter[0].replace.block", w);
        Assert.Contains("t:nope", w);
        Assert.True(behaviors.TryGet("m:d", out var def));
        Assert.Empty(def!.States["done"].OnEnter);
    }

    [Fact]
    public void ReplaceEffect_ChangesOwnCellToTargetBlock()
    {
        var registry = new BlockRegistry();
        var world = new World(registry);
        world.AddChunk(new Chunk(new ChunkPos(0, 0)));
        var machine = registry.Register(new BlockDefinition("zz:machine", true, new Color32(1, 2, 3), "zz:m"));
        var target = registry.Register(new BlockDefinition(Target, true, new Color32(4, 5, 6)));
        var def = BehaviorJson.Parse(Machine(Replace(Target)), out var error);
        Assert.True(def is not null, error);

        var active = new ActiveBehaviorSet();
        var engine = new BehaviorEngine(world, new Dictionary<ushort, BehaviorDefinition> { [machine] = def! }, active, seed: 0);
        world.SetBlock(P, machine);
        active.Add(P);

        engine.Tick();

        Assert.Equal(target, world.GetBlock(P));
    }
}
