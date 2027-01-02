using SandBox.Core;
using Xunit;

namespace Core.Tests;

// 作用 spread（向きの隣へ、このブロックと同じブロックを置く）。ID はこのテスト専用の架空のもの。
public class SpreadEffectTests : IDisposable
{
    private const string Target = "zz:target";
    private static readonly Color32 Gray = new(128, 128, 128);
    private static readonly WorldPos P = new(5, 5, 5);
    private static readonly WorldPos East = new(6, 5, 5);

    private readonly string _tmp = Path.Combine(Path.GetTempPath(), "spread_" + Guid.NewGuid().ToString("N"));

    public void Dispose()
    {
        if (Directory.Exists(_tmp)) Directory.Delete(_tmp, true);
    }

    // idle -(timer 1)-> spread（on_enter で east へ広がる）。spread 自身には遷移が無い。
    private static string Spreader(string id = "zz:spr") =>
        "{\"id\":\"" + id + "\",\"initial\":\"idle\",\"states\":{"
        + "\"idle\":{\"transitions\":[{\"when\":{\"timer\":1},\"to\":\"spread\"}]},"
        + "\"spread\":{\"transitions\":[],\"on_enter\":[{\"spread\":{\"dir\":\"east\",\"into\":[\"" + Target + "\"]}}]}}}";

    private sealed class Rig
    {
        public World World { get; }
        public Chunk Chunk { get; }
        public ActiveBehaviorSet Active { get; } = new();
        public BehaviorEngine Engine { get; }
        public BlockRegistry Registry { get; } = new();
        private readonly Dictionary<ushort, BehaviorDefinition> _behaviors = new();

        public Rig(string json)
        {
            var def = BehaviorJson.Parse(json, out var error);
            Assert.True(def is not null, error);
            var id = Registry.Register(new BlockDefinition(def!.Id + "_block", true, Gray, def.Id, null));
            _behaviors[id] = def;
            Registry.Register(new BlockDefinition(Target, true, new Color32(4, 5, 6)));
            Registry.Register(new BlockDefinition("test:stone", true, Gray));
            World = new World(Registry);
            Chunk = new Chunk(new ChunkPos(0, 0));
            World.AddChunk(Chunk);
            World.BindBehaviors(_behaviors, Active);
            Engine = new BehaviorEngine(World, _behaviors, Active, seed: 0);
        }

        public ushort SpreaderId => Registry.IdOf("zz:spr_block");
        public void Place(WorldPos pos) => World.SetBlock(pos, SpreaderId);
        public void PlaceTarget(WorldPos pos) => World.SetBlock(pos, Registry.IdOf(Target));
        public void PlaceStone(WorldPos pos) => World.SetBlock(pos, Registry.IdOf("test:stone"));
        public ushort At(WorldPos pos) => World.GetBlock(pos);
    }

    private static string Wrap(string spreadJson) =>
        "{\"id\":\"zz:spr\",\"initial\":\"idle\",\"states\":{"
        + "\"idle\":{\"transitions\":[{\"when\":{\"timer\":1},\"to\":\"spread\"}]},"
        + "\"spread\":{\"transitions\":[],\"on_enter\":[" + spreadJson + "]}}}";

    [Fact]
    public void Spread_Parses_DirAndInto()
    {
        var def = BehaviorJson.Parse(Spreader(), out var error);
        Assert.True(def is not null, error);
        var effect = Assert.IsType<SpreadEffect>(Assert.Single(def!.States["spread"].OnEnter));
        Assert.Equal(NeighborDir.East, effect.Dir);
        Assert.Equal(new[] { Target }, effect.Into);
    }

    [Theory]
    [InlineData("{\"spread\":{\"dir\":\"sideways\",\"into\":[\"zz:target\"]}}")]
    [InlineData("{\"spread\":{\"dir\":\"east\",\"into\":[]}}")]
    [InlineData("{\"spread\":{\"dir\":\"east\"}}")]
    [InlineData("{\"spread\":{\"dir\":\"east\",\"into\":\"zz:target\"}}")]
    [InlineData("{\"spread\":{\"dir\":\"east\",\"into\":[3]}}")]
    [InlineData("{\"spread\":{\"dir\":\"east\",\"into\":[\"nope\"]}}")]
    [InlineData("{\"spread\":{\"dir\":\"east\",\"into\":[\"zz:target\"],\"ticks\":2}}")]
    [InlineData("{\"spread\":{\"into\":[\"zz:target\"]}}")]
    public void Spread_InvalidShape_IsRejected(string effect)
    {
        var def = BehaviorJson.Parse(Wrap(effect), out var error);
        Assert.Null(def);
        Assert.False(string.IsNullOrEmpty(error));
    }

    [Fact]
    public void Spread_MoreThanTheLimit_IsRejected()
    {
        var names = string.Join(",", Enumerable.Range(0, EffectLimits.MaxSpreadInto + 1).Select(i => "\"zz:b" + i + "\""));
        var def = BehaviorJson.Parse(Wrap("{\"spread\":{\"dir\":\"east\",\"into\":[" + names + "]}}"), out var error);
        Assert.Null(def);
        Assert.Contains("into", error);
    }

    [Fact]
    public void Spread_MatchingNeighbor_GetsOwnBlock()
    {
        var rig = new Rig(Spreader());
        rig.Place(P);
        rig.PlaceTarget(East);
        rig.Engine.Tick();
        Assert.Equal(rig.SpreaderId, rig.At(East));
        // 広げた元のブロックは、そのまま残る
        Assert.Equal(rig.SpreaderId, rig.At(P));
    }

    [Fact]
    public void Spread_NeighborNotInInto_IsLeftAlone_ButTransitionStillHappens()
    {
        var rig = new Rig(Spreader());
        rig.Place(P);
        rig.PlaceStone(East);
        rig.Engine.Tick();
        Assert.Equal(rig.Registry.IdOf("test:stone"), rig.At(East));
        // 広がれなくても遷移は成立する（失敗で遷移を取りやめない）
        Assert.Equal("spread", rig.Engine.CurrentStateName(P));
    }

    [Fact]
    public void Spread_AirNeighbor_NotInInto_IsNotFilled()
    {
        var rig = new Rig(Spreader());
        rig.Place(P);
        rig.Engine.Tick();
        Assert.Equal(0, rig.At(East));
    }

    [Fact]
    public void Spread_ChainsOverTicks_ThroughPlacedBlocks()
    {
        // 置かれたブロックは同じ定義なので、その idle の timer が済めば、さらに隣へ広がる
        var rig = new Rig(Spreader());
        rig.Place(P);
        rig.PlaceTarget(East);
        rig.PlaceTarget(new WorldPos(7, 5, 5));
        rig.Engine.Tick();
        Assert.Equal(rig.SpreaderId, rig.At(East));
        Assert.Equal(rig.Registry.IdOf(Target), rig.At(new WorldPos(7, 5, 5)));

        rig.Engine.Tick();
        Assert.Equal(rig.SpreaderId, rig.At(new WorldPos(7, 5, 5)));
    }

    [Fact]
    public void Spread_IntoLockedFloor_IsNotPlaced()
    {
        // 底（y=0）の固定マスは置き換えない。ProtectFloor の有効時は、底に置かれた非空気を動かさない。
        // 下（down）へ広がる定義で、底の目標マスが into に一致しても置かない
        var rig = new Rig(Wrap("{\"spread\":{\"dir\":\"down\",\"into\":[\"" + Target + "\"]}}"));
        var above = new WorldPos(5, 1, 5);
        var below = new WorldPos(5, 0, 5);
        rig.Place(above);
        rig.PlaceTarget(below);
        rig.World.ProtectFloor = true;
        rig.Engine.Tick();
        Assert.Equal(rig.Registry.IdOf(Target), rig.At(below));
    }

    [Fact]
    public void Spread_UnknownIntoBlock_WarnsAndIsDropped()
    {
        Write("m", "behaviors", "s.json", Wrap("{\"spread\":{\"dir\":\"east\",\"into\":[\"t:nope\"]}}").Replace("zz:spr", "m:s"));
        var report = new LoadReport();
        var behaviors = new BehaviorRegistry();
        new ModLoader(new BlockRegistry(), new ItemRegistry(), report, behaviors, new AnimationRegistry()).LoadMods(_tmp);

        // 名前ごとの警告と、残りが無いので作用を捨てた警告の 2 件
        Assert.Equal(2, report.Warnings.Count);
        Assert.Contains(report.Warnings, w => w.Contains("spread.into") && w.Contains("t:nope"));
        Assert.Contains(report.Warnings, w => w.Contains("この作用は捨てます"));
        Assert.True(behaviors.TryGet("m:s", out var def));
        Assert.Empty(def!.States["spread"].OnEnter);
    }

    [Fact]
    public void Spread_SomeUnknownIntoBlocks_KeepsTheKnownOnes()
    {
        var blocks = new BlockRegistry();
        blocks.Register(new BlockDefinition("m:known", true, Gray));
        Write("m", "behaviors", "s.json", Wrap("{\"spread\":{\"dir\":\"east\",\"into\":[\"t:nope\",\"m:known\"]}}").Replace("zz:spr", "m:s"));
        var report = new LoadReport();
        var behaviors = new BehaviorRegistry();
        new ModLoader(blocks, new ItemRegistry(), report, behaviors, new AnimationRegistry()).LoadMods(_tmp);

        Assert.Single(report.Warnings);
        Assert.True(behaviors.TryGet("m:s", out var def));
        var effect = Assert.IsType<SpreadEffect>(Assert.Single(def!.States["spread"].OnEnter));
        Assert.Equal(new[] { "m:known" }, effect.Into);
    }

    private void Write(string mod, string kind, string file, string json)
    {
        var dir = Path.Combine(_tmp, mod, kind);
        Directory.CreateDirectory(dir);
        File.WriteAllText(Path.Combine(dir, file), json);
    }
}
