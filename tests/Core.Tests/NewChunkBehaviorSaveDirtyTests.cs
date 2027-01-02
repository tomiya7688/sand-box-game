using SandBox.Core;
using Xunit;

namespace Core.Tests;

/// <summary>
/// 新しいワールドで、生成しただけのチャンクが保存対象（SaveDirty）にならないことの回帰テスト。
/// 動きを持つブロックの初期状態は読み込み時に決定論的に作り直せるので、生成だけでは保存対象にしない。
/// 以前は World.RegisterBehaviors が初期状態を SetBehaviorState で書き、全チャンクが dirty になっていた。
/// </summary>
public class NewChunkBehaviorSaveDirtyTests
{
    private static readonly Color32 Gray = new(128, 128, 128);

    private static BehaviorDefinition Lamp() => new(
        "test:lamp",
        "dark",
        new Dictionary<string, StateDefinition>
        {
            ["dark"] = new(null, null, Array.Empty<Transition>()),
        });

    [Fact]
    public void AddChunk_WithBehaviorBlocksButNoSavedState_IsNotSaveDirty()
    {
        var registry = new BlockRegistry();
        var lamp = registry.Register(new BlockDefinition("test:lamp_block", true, Gray, "test:lamp"));
        var world = new World(registry);
        var active = new ActiveBehaviorSet();
        world.BindBehaviors(new Dictionary<ushort, BehaviorDefinition> { [lamp] = Lamp() }, active);

        var chunk = new Chunk(new ChunkPos(0, 0));
        chunk.Set(3, 10, 3, lamp);
        world.AddChunk(chunk);

        // 初期状態は作られている（動きの登録は有効）
        Assert.NotNull(chunk.GetBehaviorState(3, 10, 3));
        Assert.Single(active.Positions);
        // ただし生成しただけなので保存対象ではない
        Assert.False(chunk.SaveDirty);
    }

    [Fact]
    public void ChunkManager_GeneratedChunksWithBehaviorBlocks_AreNotSaveDirty()
    {
        var registry = new BlockRegistry();
        var lamp = registry.Register(new BlockDefinition("test:lamp_block", true, Gray, "test:lamp"));
        var world = new World(registry);
        world.BindBehaviors(new Dictionary<ushort, BehaviorDefinition> { [lamp] = Lamp() }, new ActiveBehaviorSet());

        var mgr = new ChunkManager(world, new LampGenerator(lamp), seed: 1, loadRadius: 2);
        mgr.Update(new ChunkPos(0, 0), 100);

        Assert.True(world.LoadedChunks.Count() > 16);
        Assert.Equal(0, world.LoadedChunks.Count(c => c.SaveDirty));
    }

    [Fact]
    public void AddChunk_RemovingOrphanState_StillMarksSaveDirty()
    {
        // 動きを持たないブロックに残った保存済み状態は、消すこと自体が変更なので保存対象のまま
        var registry = new BlockRegistry();
        var stone = registry.Register(new BlockDefinition("test:stone", true, Gray));
        var lamp = registry.Register(new BlockDefinition("test:lamp_block", true, Gray, "test:lamp"));
        var world = new World(registry);
        world.BindBehaviors(new Dictionary<ushort, BehaviorDefinition> { [lamp] = Lamp() }, new ActiveBehaviorSet());

        var chunk = new Chunk(new ChunkPos(0, 0));
        chunk.Set(3, 10, 3, stone);
        chunk.SetBehaviorState(3, 10, 3, new BlockBehaviorState("dark", 0, false, 0));
        chunk.SaveDirty = false;
        world.AddChunk(chunk);

        Assert.Null(chunk.GetBehaviorState(3, 10, 3));
        Assert.True(chunk.SaveDirty);
    }

    /// <summary>地面の一部に動きを持つブロックを置く生成器。保存済みの状態は持たない（新しいワールド）。</summary>
    private sealed class LampGenerator : IWorldGenerator
    {
        private readonly ushort _lamp;
        public LampGenerator(ushort lamp) => _lamp = lamp;

        public Chunk Generate(ChunkPos pos, long seed)
        {
            var chunk = new Chunk(pos);
            for (int z = 0; z < Chunk.SizeXZ; z += 4)
            for (int x = 0; x < Chunk.SizeXZ; x += 4)
                chunk.Set(x, 10, z, _lamp);
            chunk.SaveDirty = false;
            return chunk;
        }
    }
}
