using SandBox.Core;
using Xunit;

namespace Core.Tests;

/// <summary>
/// #92: 砂・赤い砂・砂利は、下が空気なら 1 ティックに 1 マスずつ落ち、固体の上に積もる。
/// 実の mods/base を読み、行動 base:gravity（効果 fall）で動くことを確かめる。
/// </summary>
public class GravityBlockTests
{
    private static string RealModsRoot()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null && !File.Exists(Path.Combine(dir.FullName, "project.godot"))) dir = dir.Parent;
        Assert.NotNull(dir);
        return Path.Combine(dir!.FullName, "mods");
    }

    private static (BlockRegistry blocks, BehaviorRegistry behaviors, LoadReport report) LoadMods()
    {
        var blocks = new BlockRegistry();
        var behaviors = new BehaviorRegistry();
        var report = new LoadReport();
        new ModLoader(blocks, new ItemRegistry(), report, behaviors, new AnimationRegistry()).LoadMods(RealModsRoot());
        return (blocks, behaviors, report);
    }

    private static Dictionary<ushort, BehaviorDefinition> BehaviorMap(BlockRegistry blocks, BehaviorRegistry behaviors)
    {
        var map = new Dictionary<ushort, BehaviorDefinition>();
        for (ushort id = 0; id < blocks.Count; id++)
        {
            var b = blocks.Get(id).Behavior;
            if (b is not null && behaviors.TryGet(b, out var def)) map[id] = def;
        }
        return map;
    }

    /// <summary>チャンク (0,0) だけ読み込んだワールドに、実の mod の動きを登録したもの。</summary>
    private sealed class Rig
    {
        public BlockRegistry Blocks { get; }
        public Dictionary<ushort, BehaviorDefinition> Map { get; }
        public World World { get; }
        public ActiveBehaviorSet Active { get; } = new();
        public BehaviorEngine Engine { get; }
        public Chunk C0 { get; }

        public Rig()
        {
            var (blocks, behaviors, _) = LoadMods();
            Blocks = blocks;
            Map = BehaviorMap(blocks, behaviors);
            World = new World(blocks);
            C0 = new Chunk(new ChunkPos(0, 0));
            World.AddChunk(C0);
            World.BindBehaviors(Map, Active);
            Engine = new BehaviorEngine(World, Map, Active, seed: 0);
        }

        public void Place(int x, int y, int z, string block) => World.SetBlock(new WorldPos(x, y, z), Blocks.IdOf(block));

        public string NameAt(int x, int y, int z) => Blocks.Get(World.GetBlock(new WorldPos(x, y, z))).Name;

        public void Ticks(int n) { for (var i = 0; i < n; i++) Engine.Tick(); }
    }

    [Fact]
    public void SandRedSandGravel_UseSharedGravityBehavior_AndModsLoadCleanly()
    {
        var (blocks, behaviors, report) = LoadMods();

        Assert.True(behaviors.TryGet("base:gravity", out _), "base:gravity が読み込まれていません");
        Assert.Empty(report.Warnings);
        foreach (var name in new[] { "base:sand", "base:red_sand", "base:gravel" })
            Assert.Equal("base:gravity", blocks.Get(blocks.IdOf(name)).Behavior);
    }

    [Fact]
    public void Sand_FallsOneCellPerTick_AndRestsOnStone()
    {
        var rig = new Rig();
        rig.Place(5, 3, 5, "base:stone");
        rig.Place(5, 10, 5, "base:sand");

        rig.Engine.Tick();
        Assert.Equal("base:sand", rig.NameAt(5, 9, 5));
        Assert.Equal("base:air", rig.NameAt(5, 10, 5));

        // 10 → 4 まで 6 ティック。石（y=3）の上で止まり、その後も動かない
        rig.Ticks(5);
        Assert.Equal("base:sand", rig.NameAt(5, 4, 5));
        rig.Ticks(10);
        Assert.Equal("base:sand", rig.NameAt(5, 4, 5));
        Assert.Equal("base:air", rig.NameAt(5, 5, 5));
    }

    [Fact]
    public void Column_MovesOnlyTheLowestCell_OneStepPerTick_NoSameTickChain()
    {
        // 落ちる途中の列: 一番下の砂だけが 1 マス落ち、その上の砂は同じティックには動かない（連鎖の上限）
        var rig = new Rig();
        rig.Place(5, 3, 5, "base:stone");
        rig.Place(5, 10, 5, "base:sand");
        rig.Place(5, 11, 5, "base:sand");
        rig.Place(5, 12, 5, "base:sand");

        rig.Engine.Tick();

        Assert.Equal("base:sand", rig.NameAt(5, 9, 5));
        Assert.Equal("base:air", rig.NameAt(5, 10, 5));
        Assert.Equal("base:sand", rig.NameAt(5, 11, 5));
        Assert.Equal("base:sand", rig.NameAt(5, 12, 5));
    }

    [Fact]
    public void Column_SettlesIntoPile_OnSolidGround()
    {
        var rig = new Rig();
        rig.Place(5, 3, 5, "base:stone");
        rig.Place(5, 10, 5, "base:sand");
        rig.Place(5, 11, 5, "base:sand");
        rig.Place(5, 12, 5, "base:sand");

        rig.Ticks(60);

        // 石の上に 4・5・6 の高さで積もり、その上は空気
        Assert.Equal("base:sand", rig.NameAt(5, 4, 5));
        Assert.Equal("base:sand", rig.NameAt(5, 5, 5));
        Assert.Equal("base:sand", rig.NameAt(5, 6, 5));
        for (int y = 7; y <= 12; y++) Assert.Equal("base:air", rig.NameAt(5, y, 5));
    }

    [Fact]
    public void Gravel_AndRedSand_FallLikeSand()
    {
        var rig = new Rig();
        rig.Place(2, 3, 2, "base:stone");
        rig.Place(2, 9, 2, "base:gravel");
        rig.Place(3, 9, 2, "base:red_sand");
        rig.Place(3, 3, 2, "base:stone");

        rig.Ticks(20);

        Assert.Equal("base:gravel", rig.NameAt(2, 4, 2));
        Assert.Equal("base:red_sand", rig.NameAt(3, 4, 2));
    }

    [Fact]
    public void RestingSand_WakesWhenSupportIsRemoved()
    {
        var rig = new Rig();
        rig.Place(5, 4, 5, "base:stone");
        rig.Place(5, 5, 5, "base:sand");

        // 支えがある間は落ちない
        rig.Ticks(10);
        Assert.Equal("base:sand", rig.NameAt(5, 5, 5));

        // 石を取り除くと、次のティックに 1 マス落ちる
        rig.World.SetBlock(new WorldPos(5, 4, 5), 0);
        rig.Engine.Tick();
        Assert.Equal("base:sand", rig.NameAt(5, 4, 5));
        Assert.Equal("base:air", rig.NameAt(5, 5, 5));
    }

    [Fact]
    public void Sand_AtChunkCorner_FallsInItsColumn_WhenNeighborChunksAreNotLoaded()
    {
        // (15, 15) は読み込み済みのチャンク (0,0) の角。隣のチャンクは読み込まれていないが、落下は同じ列なので影響しない
        var rig = new Rig();
        rig.Place(15, 3, 15, "base:stone");
        rig.Place(15, 8, 15, "base:sand");

        rig.Ticks(4);
        Assert.Equal("base:sand", rig.NameAt(15, 4, 15));
        rig.Ticks(10);
        Assert.Equal("base:sand", rig.NameAt(15, 4, 15));
    }

    [Fact]
    public void Sand_InReadOnlyChunk_DoesNotFall()
    {
        var rig = new Rig();
        rig.Place(5, 3, 5, "base:stone");
        rig.Place(5, 10, 5, "base:sand");
        rig.C0.ReadOnly = true;

        rig.Ticks(10);

        Assert.Equal("base:sand", rig.NameAt(5, 10, 5));
    }

    [Fact]
    public void FallingSand_SurvivesSaveAndReload_AndKeepsFalling()
    {
        var rig = new Rig();
        rig.Place(5, 3, 5, "base:stone");
        rig.Place(5, 10, 5, "base:sand");
        rig.Ticks(2);
        Assert.Equal("base:sand", rig.NameAt(5, 8, 5));

        // 保存して読み直し、新しいワールドに載せる。途中の位置から落下を続ける
        var ser = new ChunkSerializer();
        var loaded = ser.Deserialize(ser.Serialize(rig.C0, rig.Blocks), new ChunkPos(0, 0), rig.Blocks);
        Assert.False(loaded.Corrupt);
        Assert.NotNull(loaded.Chunk);

        var world2 = new World(rig.Blocks);
        var active2 = new ActiveBehaviorSet();
        world2.BindBehaviors(rig.Map, active2);
        world2.AddChunk(loaded.Chunk!);
        var engine2 = new BehaviorEngine(world2, rig.Map, active2, seed: 0);

        Assert.Contains(new WorldPos(5, 8, 5), active2.Positions);
        engine2.Tick();
        Assert.Equal(rig.Blocks.IdOf("base:sand"), world2.GetBlock(new WorldPos(5, 7, 5)));
        Assert.Equal(0, world2.GetBlock(new WorldPos(5, 8, 5)));
    }

    [Fact]
    public void FallEffect_TicksOutOfRange_IsRejectedAtLoad()
    {
        static string Json(int ticks) =>
            "{ \"id\": \"t:fall\", \"initial\": \"a\", \"states\": { \"a\": { \"transitions\": [], " +
            $"\"on_enter\": [ {{ \"fall\": {{ \"dir\": \"down\", \"ticks\": {ticks} }} }} ] }} }}}}";

        Assert.NotNull(BehaviorJson.Parse(Json(1), out var ok1));
        Assert.Equal("", ok1);
        Assert.NotNull(BehaviorJson.Parse(Json(20), out var ok20));
        Assert.Equal("", ok20);

        Assert.Null(BehaviorJson.Parse(Json(0), out var err0));
        Assert.NotEqual("", err0);
        Assert.Null(BehaviorJson.Parse(Json(21), out var err21));
        Assert.NotEqual("", err21);
    }
}
