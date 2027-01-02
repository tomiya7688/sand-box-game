using SandBox.Core;
using Xunit;

namespace Core.Tests;

public class CrossChunkMoveSaveTests
{
    [Fact]
    public void MoveAcrossChunkBorder_IntoLoadedNeighbour_SurvivesSaveAndReload()
    {
        var root = Path.Combine(Path.GetTempPath(), "xchunk_move_" + Guid.NewGuid().ToString("N"));
        try
        {
            var reg = new BlockRegistry();
            var stone = reg.Register(new BlockDefinition("base:stone", true, default));

            var world = new World(reg);
            var c0 = new Chunk(new ChunkPos(0, 0));
            var c1 = new Chunk(new ChunkPos(1, 0));
            world.AddChunk(c0);
            world.AddChunk(c1);

            // チャンク (0,0) の東端 (local x=15) から、隣の読み込み済みチャンク (1,0) の西端 (local x=0) へ移す
            var from = new WorldPos(15, 5, 5);
            var to = new WorldPos(16, 5, 5);
            world.SetBlock(from, stone);
            Assert.Equal(new ChunkPos(0, 0), from.Chunk);
            Assert.Equal(new ChunkPos(1, 0), to.Chunk);

            world.MoveBlocks(new List<(WorldPos, WorldPos)> { (from, to) });
            Assert.Equal((ushort)0, world.GetBlock(from));
            Assert.Equal(stone, world.GetBlock(to));

            // 移動後の両チャンクを、ゲームの保存経路（ChunkManager.SaveDirtyChunks）で保存する
            var save = new WorldSaveService(root);
            var mgr = new ChunkManager(world, new EmptyGenerator(), seed: 1, loadRadius: 2, save: save, registry: reg);
            Assert.Empty(mgr.SaveDirtyChunks(save, reg));
            Assert.False(c0.SaveDirty);
            Assert.False(c1.SaveDirty);

            // 保存したファイルを読み直して確かめる
            var loaded0 = save.LoadChunk(new ChunkPos(0, 0), reg);
            var loaded1 = save.LoadChunk(new ChunkPos(1, 0), reg);
            Assert.False(loaded0.Corrupt);
            Assert.False(loaded1.Corrupt);
            Assert.NotNull(loaded0.Chunk);
            Assert.NotNull(loaded1.Chunk);
            Assert.Equal((ushort)0, loaded0.Chunk!.Get(15, 5, 5));
            Assert.Equal(stone, loaded1.Chunk!.Get(0, 5, 5));
        }
        finally
        {
            if (Directory.Exists(root)) Directory.Delete(root, recursive: true);
        }
    }

    // 読み込みは行わないので、生成は呼ばれない（地形の登録ブロックに依存しないため）
    private sealed class EmptyGenerator : IWorldGenerator
    {
        public Chunk Generate(ChunkPos pos, long seed) => new Chunk(pos);
    }
}
