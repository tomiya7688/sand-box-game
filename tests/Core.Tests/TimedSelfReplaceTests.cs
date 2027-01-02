using SandBox.Core;
using Xunit;

namespace Core.Tests;

// 時間後に自分を消す・別のブロックに変える（仮設の足場・崩れる床）。既存の作用 replace と遷移 timer で書けることを確かめる（#377）。
// ID はこのテスト専用の架空のもの。
public class TimedSelfReplaceTests
{
    private static readonly Color32 Gray = new(128, 128, 128);
    private static readonly WorldPos P = new(5, 5, 5);

    // scaffold -(timer 2)-> gone（on_enter で replace）
    private static string Scaffold(string replaceBlock) =>
        "{\"id\":\"zz:scaffold\",\"initial\":\"scaffold\",\"states\":{"
        + "\"scaffold\":{\"transitions\":[{\"when\":{\"timer\":2},\"to\":\"gone\"}]},"
        + "\"gone\":{\"transitions\":[],\"on_enter\":[{\"replace\":{\"block\":\"" + replaceBlock + "\"}}]}}}";

    private sealed class Rig
    {
        public World World { get; }
        public ActiveBehaviorSet Active { get; } = new();
        public BehaviorEngine Engine { get; }
        public BlockRegistry Registry { get; } = new();

        public Rig(string json)
        {
            var def = BehaviorJson.Parse(json, out var error);
            Assert.True(def is not null, error);
            var id = Registry.Register(new BlockDefinition("zz:scaffold_block", true, Gray, def!.Id, null));
            Registry.Register(new BlockDefinition("zz:rubble", true, new Color32(4, 5, 6)));
            var behaviors = new Dictionary<ushort, BehaviorDefinition> { [id] = def! };
            World = new World(Registry);
            World.AddChunk(new Chunk(new ChunkPos(0, 0)));
            World.BindBehaviors(behaviors, Active);
            Engine = new BehaviorEngine(World, behaviors, Active, seed: 0);
            World.SetBlock(P, id);
        }
    }

    [Fact]
    public void AfterTimer_ReplaceWithAir_RemovesItself()
    {
        var rig = new Rig(Scaffold("base:air"));
        rig.Engine.Tick();
        Assert.NotEqual(0, rig.World.GetBlock(P));
        rig.Engine.Tick();
        Assert.Equal(0, rig.World.GetBlock(P));
    }

    [Fact]
    public void AfterTimer_ReplaceWithOtherBlock_ChangesItself()
    {
        var rig = new Rig(Scaffold("zz:rubble"));
        rig.Engine.Tick();
        rig.Engine.Tick();
        Assert.Equal(rig.Registry.IdOf("zz:rubble"), rig.World.GetBlock(P));
    }
}
