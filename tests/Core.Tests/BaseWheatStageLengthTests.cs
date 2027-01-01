using SandBox.Core;

namespace Core.Tests;

/// <summary>
/// #313: 実 mods/base の小麦の段階の長さを、実データのまま tick を進めて確かめる。
/// 段階 1・2 は水が隣にあり耕地の上にある状態で 60 tick ごとに次の段階へ変わり、段階 3（実る）は時間では変わらない。
/// </summary>
public class BaseWheatStageLengthTests
{
    private static string RealModsRoot()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null && !File.Exists(Path.Combine(dir.FullName, "project.godot"))) dir = dir.Parent;
        Assert.NotNull(dir);
        return Path.Combine(dir!.FullName, "mods");
    }

    private sealed class Rig
    {
        public BlockRegistry Blocks { get; } = new();
        public World World { get; }
        public BehaviorEngine Engine { get; }

        public Rig()
        {
            var behaviors = new BehaviorRegistry();
            new ModLoader(Blocks, new ItemRegistry(), new LoadReport(), behaviors, new AnimationRegistry())
                .LoadMods(RealModsRoot());
            World = new World(Blocks);
            World.AddChunk(new Chunk(new ChunkPos(0, 0)));

            var map = new Dictionary<ushort, BehaviorDefinition>();
            for (ushort id = 0; id < Blocks.Count; id++)
            {
                var b = Blocks.Get(id).Behavior;
                if (b is not null && behaviors.TryGet(b, out var def)) map[id] = def;
            }
            var active = new ActiveBehaviorSet();
            World.BindBehaviors(map, active);
            Engine = new BehaviorEngine(World, map, active, seed: 0);
        }

        public void Ticks(int n) { for (var i = 0; i < n; i++) Engine.Tick(); }

        public string BlockAt(WorldPos p) => Blocks.Get(World.GetBlock(p)).Name;
    }

    // 耕地の上の小麦、東に水。耕地（下）がないと枯れるので、必ず耕地を置く。
    private static readonly WorldPos Plot = new(5, 5, 5);

    private static void PlantWheat(Rig rig, string stage)
    {
        rig.World.SetBlock(new WorldPos(Plot.X, Plot.Y - 1, Plot.Z), rig.Blocks.IdOf("base:farmland"));
        rig.World.SetBlock(new WorldPos(Plot.X + 1, Plot.Y, Plot.Z), rig.Blocks.IdOf("base:water"));
        rig.World.SetBlock(Plot, rig.Blocks.IdOf(stage));
    }

    [Fact]
    public void Stage1_ChangesToStage2_Exactly60TicksAfterPlanting()
    {
        var rig = new Rig();
        PlantWheat(rig, "base:wheat_seed_stage_1");

        rig.Ticks(59);
        Assert.Equal("base:wheat_seed_stage_1", rig.BlockAt(Plot));

        rig.Ticks(1);
        Assert.Equal("base:wheat_seed_stage_2", rig.BlockAt(Plot));
    }

    [Fact]
    public void Stage2_ChangesToRipeStage3_Exactly60TicksAfterStage2Starts()
    {
        var rig = new Rig();
        PlantWheat(rig, "base:wheat_seed_stage_2");

        rig.Ticks(59);
        Assert.Equal("base:wheat_seed_stage_2", rig.BlockAt(Plot));

        rig.Ticks(1);
        Assert.Equal("base:wheat_seed_stage_3", rig.BlockAt(Plot));
    }

    [Fact]
    public void RipeStage3_DoesNotChangeWithTime_OnlyPlayerHarvestChangesIt()
    {
        var rig = new Rig();
        PlantWheat(rig, "base:wheat_seed_stage_3");

        rig.Ticks(1200);

        Assert.Equal("base:wheat_seed_stage_3", rig.BlockAt(Plot));
        Assert.Equal("ripe", rig.Engine.CurrentStateName(Plot));
    }

    [Fact]
    public void WholeGrowth_FromSeedToRipe_TakesTwoStagesOf60Ticks()
    {
        var rig = new Rig();
        PlantWheat(rig, "base:wheat_seed_stage_1");

        rig.Ticks(119);
        Assert.Equal("base:wheat_seed_stage_2", rig.BlockAt(Plot));

        rig.Ticks(1);
        Assert.Equal("base:wheat_seed_stage_3", rig.BlockAt(Plot));
    }
}
