using SandBox.Core;
using Xunit;

namespace Core.Tests;

/// <summary>
/// #532: 周りが変わらない限り何も起きないブロック（静かな土・砂）は、毎ティック調べない。
/// 地形には動きを持つ土と砂が数万個あり、全部を毎ティック調べると 1 ティックが 0.2 秒を超えて画面が固まる。
/// 周りが変わったら、同じティックの規則で起きる。
/// </summary>
public class BehaviorSleepTests
{
    private sealed class Rig
    {
        public BlockRegistry Blocks { get; } = new();
        public World World { get; }
        public ActiveBehaviorSet Active { get; } = new();
        public BehaviorEngine Engine { get; }

        public Rig()
        {
            var dir = new DirectoryInfo(AppContext.BaseDirectory);
            while (!File.Exists(Path.Combine(dir!.FullName, "project.godot"))) dir = dir.Parent;
            var behaviors = new BehaviorRegistry();
            new ModLoader(Blocks, new ItemRegistry(), new LoadReport(), behaviors, new AnimationRegistry())
                .LoadMods(Path.Combine(dir.FullName, "mods"));
            var map = new Dictionary<ushort, BehaviorDefinition>();
            for (ushort id = 0; id < Blocks.Count; id++)
                if (Blocks.Get(id).Behavior is { } b && behaviors.TryGet(b, out var def)) map[id] = def;
            World = new World(Blocks);
            World.BindBehaviors(map, Active);
            World.AddChunk(new Chunk(new ChunkPos(0, 0)));
            Engine = new BehaviorEngine(World, map, Active, seed: 0);
        }

        public void Place(WorldPos p, string block) => World.SetBlock(p, Blocks.IdOf(block));
        public string NameAt(WorldPos p) => Blocks.Get(World.GetBlock(p)).Name;
        public void Ticks(int n) { for (var i = 0; i < n; i++) Engine.Tick(); }
    }

    [Fact]
    public void RestingBlocks_AreNotVisitedEveryTick()
    {
        var rig = new Rig();
        for (int x = 0; x < 8; x++)
        {
            rig.Place(new WorldPos(x, 1, 3), "base:stone");
            rig.Place(new WorldPos(x, 2, 3), "base:dirt");
            rig.Place(new WorldPos(x, 3, 3), "base:sand");
        }
        rig.Ticks(3);
        Assert.Equal(0, rig.Active.AwakeCount);
        Assert.Equal(16, rig.Active.Positions.Count);
    }

    [Fact]
    public void SleepingSand_WakesWhenSupportIsRemoved()
    {
        var rig = new Rig();
        rig.Place(new WorldPos(5, 3, 5), "base:stone");
        rig.Place(new WorldPos(5, 4, 5), "base:sand");
        rig.Ticks(3);
        Assert.Equal(0, rig.Active.AwakeCount);

        rig.World.SetBlock(new WorldPos(5, 3, 5), 0);
        rig.Ticks(1);
        Assert.Equal("base:sand", rig.NameAt(new WorldPos(5, 3, 5)));
    }

    [Fact]
    public void SleepingBlock_WakesWhenANeighboringChunkAppears()
    {
        var rig = new Rig();
        // x=15 の土の上は空気。隣のチャンクを足しても上の草は来ないが、端の位置は起こし直す
        rig.Place(new WorldPos(15, 2, 3), "base:dirt");
        rig.Ticks(2);
        Assert.Equal(0, rig.Active.AwakeCount);
        rig.World.AddChunk(new Chunk(new ChunkPos(1, 0)));
        Assert.Equal(1, rig.Active.AwakeCount);
    }
}
