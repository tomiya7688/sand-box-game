using SandBox.Core;
using Xunit;

namespace Core.Tests;

/// <summary>
/// Issue #230: 生成器（fallback）の Generate が例外を投げると、ChunkManager.Update 全体が中断し、
/// チャンクが 1 つも追加されず、次のフレームも同じ位置で同じ例外になる。
/// </summary>
public class GeneratorFailure230Tests
{
    /// <summary>指定した位置だけ例外を投げ、それ以外は平地を生成する生成器。</summary>
    private sealed class ThrowingAtGenerator : IWorldGenerator
    {
        private readonly IWorldGenerator _inner;
        private readonly ChunkPos _failAt;

        /// <summary>失敗する位置で Generate が呼ばれた回数。</summary>
        public int FailCalls { get; private set; }

        public ThrowingAtGenerator(IWorldGenerator inner, ChunkPos failAt)
        {
            _inner = inner;
            _failAt = failAt;
        }

        public Chunk Generate(ChunkPos pos, long seed)
        {
            if (pos.Equals(_failAt))
            {
                FailCalls++;
                throw new InvalidOperationException("generator failure at " + pos);
            }
            return _inner.Generate(pos, seed);
        }
    }

    [Fact]
    public void GeneratorException_DoesNotAbortUpdate_AndOtherChunksStillLoad()
    {
        var reg = new BlockRegistry();
        reg.Register(new BlockDefinition("base:stone", true, new Color32(128, 128, 128)));
        reg.Register(new BlockDefinition("base:dirt", true, new Color32(134, 96, 67)));
        reg.Register(new BlockDefinition("base:grass", true, new Color32(0, 200, 0)));
        var world = new World(reg);
        var gen = new ThrowingAtGenerator(new FlatTerrainGenerator(reg, 8, FlatTestNames.Base), new ChunkPos(0, 0));
        var mgr = new ChunkManager(world, gen, seed: 1, loadRadius: 1);

        // 期待: 生成器の例外で Update が落ちず、失敗したチャンク以外は読み込まれる。
        // 現状: Update から例外が伝播し、チャンクは 1 つも追加されない（#230）。
        var ex = Record.Exception(() => mgr.Update(new ChunkPos(0, 0), 100));

        Assert.Null(ex);
        var failedChunk = world.GetChunk(new ChunkPos(0, 0));
        Assert.NotNull(failedChunk);
        Assert.Equal((ushort)0, failedChunk.Get(0, 0, 0)); // ID 0 は air
        Assert.NotNull(world.GetChunk(new ChunkPos(1, 0)));
    }

    /// <summary>警告の文は Godot 層（Main）が出す。ここでは、その元になる OnGenerateFailed の回数を確かめる。</summary>
    [Fact]
    public void GeneratorException_ReportsOnce_AndDoesNotRetryInSameSession()
    {
        var reg = new BlockRegistry();
        reg.Register(new BlockDefinition("base:stone", true, new Color32(128, 128, 128)));
        reg.Register(new BlockDefinition("base:dirt", true, new Color32(134, 96, 67)));
        reg.Register(new BlockDefinition("base:grass", true, new Color32(0, 200, 0)));
        var world = new World(reg);
        var failAt = new ChunkPos(0, 0);
        var gen = new ThrowingAtGenerator(new FlatTerrainGenerator(reg, 8, FlatTestNames.Base), failAt);
        var mgr = new ChunkManager(world, gen, seed: 1, loadRadius: 1);
        var reported = new List<ChunkPos>();
        mgr.OnGenerateFailed += (pos, _) => reported.Add(pos);

        mgr.Update(failAt, 100);
        mgr.Update(failAt, 100);
        Assert.Equal(1, gen.FailCalls);
        Assert.Equal(failAt, Assert.Single(reported));

        // 一度解放してから戻っても、生成をやり直さず、通知も増えない
        mgr.Update(new ChunkPos(10, 0), 100);
        Assert.Null(world.GetChunk(failAt));
        mgr.Update(failAt, 100);
        Assert.NotNull(world.GetChunk(failAt));
        Assert.Equal(1, gen.FailCalls);
        Assert.Single(reported);
    }
}
