using SandBox.Core;
using Xunit;

namespace Core.Tests;

public class FinalFixTests2 : IDisposable
{
    private readonly string _tmp = Path.Combine(Path.GetTempPath(), "finalfix_" + Guid.NewGuid().ToString("N"));

    public void Dispose()
    {
        if (Directory.Exists(_tmp)) Directory.Delete(_tmp, true);
    }

    private void Write(string kind, string file, string json)
    {
        var dir = Path.Combine(_tmp, "m", kind);
        Directory.CreateDirectory(dir);
        File.WriteAllText(Path.Combine(dir, file), json);
    }

    private (LoadReport report, BlockRegistry blocks, ItemRegistry items, BehaviorRegistry behaviors, AnimationRegistry anims) Load()
    {
        var report = new LoadReport();
        var blocks = new BlockRegistry();
        var items = new ItemRegistry();
        var behaviors = new BehaviorRegistry();
        var anims = new AnimationRegistry();
        new ModLoader(blocks, items, report, behaviors, anims).LoadMods(_tmp);
        return (report, blocks, items, behaviors, anims);
    }

    private static string Behavior(string stateName) =>
        "{ \"id\": \"m:d\", \"initial\": " + System.Text.Json.JsonSerializer.Serialize(stateName)
        + ", \"states\": { " + System.Text.Json.JsonSerializer.Serialize(stateName) + ": { \"transitions\": [] } } }";

    // ---- F-I1
    [Fact]
    public void StateNameOverLimit_IsDroppedWithWarning()
    {
        Write("behaviors", "long.json", Behavior(new string('a', BehaviorDefinition.MaxStateNameBytes + 1)));
        var (report, _, _, behaviors, _) = Load();
        Assert.Equal(0, behaviors.Count);
        Assert.Contains(report.Warnings, w => w.Contains("long.json"));
    }

    [Fact]
    public void StateNameOverLimitInBytes_IsDroppedWithWarning()
    {
        // 文字数は上限以下でも UTF-8 のバイト数が上限を超える
        Write("behaviors", "wide.json", Behavior(new string('あ', BehaviorDefinition.MaxStateNameBytes / 3 + 1)));
        var (report, _, _, behaviors, _) = Load();
        Assert.Equal(0, behaviors.Count);
        Assert.Contains(report.Warnings, w => w.Contains("wide.json"));
    }

    [Fact]
    public void StateNameAtLimit_Loads()
    {
        Write("behaviors", "ok.json", Behavior(new string('a', BehaviorDefinition.MaxStateNameBytes)));
        var (report, _, _, behaviors, _) = Load();
        Assert.Equal(1, behaviors.Count);
        Assert.Empty(report.Warnings);
    }

    [Fact]
    public void EmptyStateName_IsDroppedWithWarning()
    {
        Write("behaviors", "empty.json", Behavior(""));
        var (report, _, _, behaviors, _) = Load();
        Assert.Equal(0, behaviors.Count);
        Assert.Contains(report.Warnings, w => w.Contains("empty.json"));
    }

    [Fact]
    public void SerializerLimit_IsTheSharedConstant()
    {
        var reg = new BlockRegistry();
        var chunk = new Chunk(new ChunkPos(0, 0));
        chunk.SetBehaviorState(0, 0, 0, new BlockBehaviorState(new string('a', BehaviorDefinition.MaxStateNameBytes), 0, false, 0));
        new ChunkSerializer().Serialize(chunk, reg);
        chunk.SetBehaviorState(0, 0, 0, new BlockBehaviorState(new string('a', BehaviorDefinition.MaxStateNameBytes + 1), 0, false, 0));
        Assert.Throws<ChunkNotSavableException>(() => new ChunkSerializer().Serialize(chunk, reg));
    }

    private static (BlockRegistry reg, World world, Chunk good, Chunk bad) TwoChunks()
    {
        var reg = new BlockRegistry();
        reg.Register(new BlockDefinition("base:stone", true, new Color32(1, 1, 1)));
        reg.Register(new BlockDefinition("base:dirt", true, new Color32(134, 96, 67)));
        reg.Register(new BlockDefinition("base:grass", true, new Color32(1, 1, 1)));
        var world = new World(reg);
        var bad = new Chunk(new ChunkPos(0, 0));
        var good = new Chunk(new ChunkPos(1, 0));
        world.AddChunk(bad);
        world.AddChunk(good);
        bad.SetBehaviorState(0, 0, 0, new BlockBehaviorState(new string('a', BehaviorDefinition.MaxStateNameBytes + 1), 0, false, 0));
        bad.SaveDirty = true;
        good.SaveDirty = true;
        return (reg, world, good, bad);
    }

    [Fact]
    public void SaveDirtyChunks_BadChunkDoesNotStopOthers()
    {
        var (reg, world, good, bad) = TwoChunks();
        var save = new WorldSaveService(Path.Combine(_tmp, "save"));
        var mgr = new ChunkManager(world, new FlatTerrainGenerator(reg, 1, FlatTestNames.Base), 1, 1, save, reg);
        var failed = mgr.SaveDirtyChunks(save, reg);
        Assert.Equal(new[] { bad.Pos }, failed.ToArray());
        Assert.True(bad.SaveDirty);
        Assert.False(good.SaveDirty);
    }

    [Fact]
    public void Update_BadChunkIsKeptDirtyAndReported_OthersStillUnload()
    {
        var (reg, world, good, bad) = TwoChunks();
        var save = new WorldSaveService(Path.Combine(_tmp, "save"));
        var mgr = new ChunkManager(world, new FlatTerrainGenerator(reg, 1, FlatTestNames.Base), 1, 0, save, reg);
        var failed = mgr.Update(new ChunkPos(100, 100), 0);
        Assert.Equal(new[] { bad.Pos }, failed.ToArray());
        Assert.NotNull(world.GetChunk(bad.Pos));
        Assert.True(bad.SaveDirty);
        Assert.Null(world.GetChunk(good.Pos));
    }

    // ---- F-I5
    [Fact]
    public void UnknownBlockKey_DropsBlockWithWarning()
    {
        Write("blocks", "typo.json", "{ \"id\": \"m:b\", \"opaqe\": false, \"color\": [1,2,3] }");
        var (report, blocks, _, _, _) = Load();
        Assert.False(blocks.TryIdOf("m:b", out _));
        Assert.Contains(report.Warnings, w => w.Contains("typo.json") && w.Contains("opaqe"));
    }

    [Fact]
    public void UnknownItemKey_DropsItemWithWarning()
    {
        Write("blocks", "b.json", "{ \"id\": \"m:b\", \"color\": [1,2,3] }");
        Write("items", "i.json", "{ \"id\": \"m:i\", \"places-block\": \"m:b\" }");
        var (report, _, items, _, _) = Load();
        Assert.False(items.TryIdOf("m:i", out _));
        Assert.Contains(report.Warnings, w => w.Contains("i.json") && w.Contains("places-block"));
    }

    [Fact]
    public void UnknownKeyInWhen_DropsBehaviorWithWarning()
    {
        Write("behaviors", "w.json", "{ \"id\": \"m:d\", \"initial\": \"a\", \"states\": { \"a\": { \"transitions\": [ { \"to\": \"a\", \"when\": { \"timer\": 5, \"typo\": 1 } } ] } } }");
        var (report, _, _, behaviors, _) = Load();
        Assert.Equal(0, behaviors.Count);
        Assert.Contains(report.Warnings, w => w.Contains("w.json") && w.Contains("typo"));
    }

    [Fact]
    public void UnknownKeyInTransition_DropsBehaviorWithWarning()
    {
        Write("behaviors", "t.json", "{ \"id\": \"m:d\", \"initial\": \"a\", \"states\": { \"a\": { \"transitions\": [ { \"to\": \"a\", \"when\": { \"timer\": 5 }, \"extra\": 1 } ] } } }");
        var (report, _, _, behaviors, _) = Load();
        Assert.Equal(0, behaviors.Count);
        Assert.Contains(report.Warnings, w => w.Contains("t.json") && w.Contains("extra"));
    }

    [Fact]
    public void UnknownAnimationKey_DropsAnimationWithWarning()
    {
        Write("animations", "a.json", "{ \"id\": \"m:a\", \"duration\": 1, \"easing\": \"linear\", \"keyframes\": [ { \"time\": 0 }, { \"time\": 1 } ] }");
        var (report, _, _, _, anims) = Load();
        Assert.False(anims.TryGet("m:a", out _));
        Assert.Contains(report.Warnings, w => w.Contains("a.json") && w.Contains("easing"));
    }

    [Fact]
    public void UnknownKeyframeKey_DropsAnimationWithWarning()
    {
        Write("animations", "k.json", "{ \"id\": \"m:a\", \"duration\": 1, \"keyframes\": [ { \"time\": 0, \"pos\": [0,0,0] }, { \"time\": 1 } ] }");
        var (report, _, _, _, anims) = Load();
        Assert.False(anims.TryGet("m:a", out _));
        Assert.Contains(report.Warnings, w => w.Contains("k.json") && w.Contains("pos"));
    }

    // ---- F-M1
    [Fact]
    public void AddChunk_DropsStoredStatesAtPositionsWithoutBehaviorBlock()
    {
        var reg = new BlockRegistry();
        var stone = reg.Register(new BlockDefinition("m:stone", true, new Color32(1, 1, 1)));
        var doorBlock = reg.Register(new BlockDefinition("m:door", true, new Color32(1, 1, 1), "m:d"));
        var def = new BehaviorDefinition("m:d", "closed", new Dictionary<string, StateDefinition>
        {
            ["closed"] = new(null, null, new List<Transition>()),
        });
        var world = new World(reg);
        var active = new ActiveBehaviorSet();
        world.BindBehaviors(new Dictionary<ushort, BehaviorDefinition> { [doorBlock] = def }, active);

        var chunk = new Chunk(new ChunkPos(0, 0));
        chunk.Set(1, 1, 1, doorBlock);
        chunk.Set(2, 1, 1, stone);
        chunk.SetBehaviorState(1, 1, 1, new BlockBehaviorState("closed", 5, false, 0));
        chunk.SetBehaviorState(2, 1, 1, new BlockBehaviorState("closed", 5, false, 0));
        chunk.SetBehaviorState(3, 1, 1, new BlockBehaviorState("closed", 5, false, 0)); // Air
        world.AddChunk(chunk);

        Assert.NotNull(chunk.GetBehaviorState(1, 1, 1));
        Assert.Equal(5, chunk.GetBehaviorState(1, 1, 1)!.Value.TicksInState);
        Assert.Null(chunk.GetBehaviorState(2, 1, 1));
        Assert.Null(chunk.GetBehaviorState(3, 1, 1));
        Assert.Single(chunk.BehaviorStates);
    }

    // ---- F-integration
    [Fact]
    public void RealMods_Door_FullPath_PlaceInteractTickSaveReload()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null && !File.Exists(Path.Combine(dir.FullName, "project.godot"))) dir = dir.Parent;
        Assert.NotNull(dir);

        var report = new LoadReport();
        var blocks = new BlockRegistry();
        var behaviors = new BehaviorRegistry();
        var anims = new AnimationRegistry();
        new ModLoader(blocks, new ItemRegistry(), report, behaviors, anims).LoadMods(Path.Combine(dir!.FullName, "mods"));
        Assert.Empty(report.Warnings);

        var byBlock = new Dictionary<ushort, BehaviorDefinition>();
        for (int id = 0; id < blocks.Count; id++)
            if (blocks.Get((ushort)id).Behavior is { } b && behaviors.TryGet(b, out var bd)) byBlock[(ushort)id] = bd;
        var doorId = blocks.IdOf("base:door");
        Assert.Contains(doorId, byBlock.Keys);
        Assert.Contains(doorId, AnimatedBlocks.Compute(byBlock, anims));

        var world = new World(blocks);
        var active = new ActiveBehaviorSet();
        world.BindBehaviors(byBlock, active);
        var cp = new ChunkPos(0, 0);
        world.AddChunk(new Chunk(cp));
        var pos = new WorldPos(3, 10, 4);
        world.SetBlock(pos, doorId);
        var engine = new BehaviorEngine(world, byBlock, active, seed: 0);
        var chunk = world.GetChunk(cp)!;
        Assert.Equal("closed", chunk.GetBehaviorState(3, 10, 4)!.Value.CurrentState);

        engine.Interact(pos);
        for (int i = 0; i < 21; i++) engine.Tick();
        Assert.Equal("open", chunk.GetBehaviorState(3, 10, 4)!.Value.CurrentState);

        var save = new WorldSaveService(Path.Combine(_tmp, "world"));
        save.SaveChunk(chunk, blocks);
        var loaded = save.LoadChunk(cp, blocks);
        Assert.False(loaded.Corrupt);
        Assert.Empty(loaded.Warnings);

        var world2 = new World(blocks);
        var active2 = new ActiveBehaviorSet();
        world2.BindBehaviors(byBlock, active2);
        world2.AddChunk(loaded.Chunk!);
        Assert.Equal(doorId, world2.GetBlock(pos));
        Assert.True(active2.Contains(pos));
        Assert.Equal("open", loaded.Chunk!.GetBehaviorState(3, 10, 4)!.Value.CurrentState);
    }
}
