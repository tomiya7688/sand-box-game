using SandBox.Core;
using Xunit;

namespace Core.Tests;

public class TickSchedulerTests
{
    private sealed class CountingTicker : IBlockTicker
    {
        public List<WorldPos> Calls { get; } = new();
        public void Tick(World world, WorldPos pos, ushort id) => Calls.Add(pos);
    }

    private static (World world, BlockRegistry reg, TickScheduler sched) Make()
    {
        var reg = new BlockRegistry();
        var world = new World(reg);
        return (world, reg, new TickScheduler(world, reg, ticksPerSecond: 20));
    }

    [Fact]
    public void Advance_RunsFixedNumberOfTicks()
    {
        var (_, _, sched) = Make();
        sched.Advance(0.5);
        Assert.Equal(10, sched.TickCount);
    }

    [Fact]
    public void Advance_CarriesRemainderBetweenCalls()
    {
        var (_, _, sched) = Make();
        sched.Advance(0.03);
        sched.Advance(0.03);
        Assert.Equal(1, sched.TickCount);
    }

    [Fact]
    public void Advance_CapsTicksPerCall()
    {
        var (_, _, sched) = Make();
        sched.Advance(100.0);
        Assert.Equal(10, sched.TickCount);
        // 遅れを溜め込まず、次の呼び出しで追いつき続けない
        sched.Advance(0.0);
        Assert.Equal(10, sched.TickCount);
    }

    [Fact]
    public void Fraction_IsHalfWayAfterHalfATick()
    {
        var (_, _, sched) = Make();
        sched.Advance(0.025); // 1 ティック（0.05 秒）の半分
        Assert.Equal(0, sched.TickCount);
        Assert.Equal(0.5, sched.Fraction, 6);
    }

    [Fact]
    public void Advance_IgnoresNegativeDelta()
    {
        var (_, _, sched) = Make();
        sched.Advance(-1.0);
        Assert.Equal(0, sched.TickCount);
    }

    [Fact]
    public void Tick_CallsTickerOnlyForRegisteredBlocks()
    {
        var (world, reg, sched) = Make();
        var grass = reg.Register(new BlockDefinition("test:grass", true, new Color32(0, 200, 0)));
        var stone = reg.Register(new BlockDefinition("test:stone", true, new Color32(100, 100, 100)));
        world.AddChunk(new Chunk(new ChunkPos(0, 0)));
        world.SetBlock(new WorldPos(1, 2, 3), grass);
        world.SetBlock(new WorldPos(4, 5, 6), stone);

        var ticker = new CountingTicker();
        sched.RegisterTicker(grass, ticker);
        sched.Advance(0.05);

        Assert.Equal(1, sched.TickCount);
        Assert.Single(ticker.Calls);
        Assert.Equal(new WorldPos(1, 2, 3), ticker.Calls[0]);
    }

    [Fact]
    public void Tick_OnlyVisitsLoadedChunks()
    {
        var (world, reg, sched) = Make();
        var grass = reg.Register(new BlockDefinition("test:grass", true, new Color32(0, 200, 0)));
        world.AddChunk(new Chunk(new ChunkPos(-1, 0)));
        world.SetBlock(new WorldPos(-1, 0, 0), grass);
        var ticker = new CountingTicker();
        sched.RegisterTicker(grass, ticker);

        sched.Advance(0.05);
        Assert.Single(ticker.Calls);
        Assert.Equal(new WorldPos(-1, 0, 0), ticker.Calls[0]);

        world.RemoveChunk(new ChunkPos(-1, 0));
        sched.Advance(0.05);
        Assert.Single(ticker.Calls);
    }

    // ティック中に自分を隣のセルへ動かすブロック（同じティックで 2 回動かないことを見る）
    private sealed class MoveEastTicker : IBlockTicker
    {
        public int Calls { get; private set; }
        public void Tick(World world, WorldPos pos, ushort id)
        {
            Calls++;
            world.SetBlock(pos, 0);
            world.SetBlock(new WorldPos(pos.X + 1, pos.Y, pos.Z), id);
        }
    }

    // #153 の 1: 同じティック内で、動かされた先のブロックを 2 回 Tick しない
    [Fact]
    public void Tick_block_moved_forward_by_its_own_ticker_is_ticked_once()
    {
        var (world, reg, sched) = Make();
        var mover = reg.Register(new BlockDefinition("test:mover", true, new Color32(0, 0, 200)));
        world.AddChunk(new Chunk(new ChunkPos(0, 0)));
        world.SetBlock(new WorldPos(1, 2, 3), mover);
        var ticker = new MoveEastTicker();
        sched.RegisterTicker(mover, ticker);

        sched.Advance(0.05);

        Assert.Equal(1, ticker.Calls);
        Assert.Equal(mover, world.GetBlock(new WorldPos(2, 2, 3)));
    }

    // #153 の 2: 同じ ticker を同じ id に 2 回登録しても 1 ティックに 1 回だけ走る
    [Fact]
    public void Tick_same_ticker_registered_twice_runs_once_per_tick()
    {
        var (world, reg, sched) = Make();
        var grass = reg.Register(new BlockDefinition("test:grass", true, new Color32(0, 200, 0)));
        world.AddChunk(new Chunk(new ChunkPos(0, 0)));
        world.SetBlock(new WorldPos(1, 2, 3), grass);
        var ticker = new CountingTicker();
        sched.RegisterTicker(grass, ticker);
        sched.RegisterTicker(grass, ticker);

        sched.Advance(0.05);

        Assert.Single(ticker.Calls);
    }

    // #153 の 2: ティック中に同じ id へ登録しても例外にならない
    private sealed class RegistersDuringTickTicker : IBlockTicker
    {
        public TickScheduler? Sched { get; set; }
        public ushort Id { get; set; }
        public CountingTicker Added { get; } = new();
        private bool _done;
        public void Tick(World world, WorldPos pos, ushort id)
        {
            if (_done || Sched is null) return;
            _done = true;
            Sched.RegisterTicker(Id, Added);
        }
    }

    [Fact]
    public void Tick_registering_same_id_during_tick_does_not_throw()
    {
        var (world, reg, sched) = Make();
        var grass = reg.Register(new BlockDefinition("test:grass", true, new Color32(0, 200, 0)));
        world.AddChunk(new Chunk(new ChunkPos(0, 0)));
        world.SetBlock(new WorldPos(1, 2, 3), grass);
        var ticker = new RegistersDuringTickTicker { Sched = sched, Id = grass };
        sched.RegisterTicker(grass, ticker);

        var ex = Record.Exception(() => sched.Advance(0.05));

        Assert.Null(ex);
        Assert.Equal(1, sched.TickCount);
    }

    // #153 の 3: 経過時間が無限大でも、その後のティックが止まらない
    [Fact]
    public void Advance_after_infinite_delta_keeps_ticking()
    {
        var (_, _, sched) = Make();
        sched.Advance(double.PositiveInfinity);
        sched.Advance(0.05);
        Assert.Equal(1, sched.TickCount);
        Assert.True(double.IsFinite(sched.Fraction));
    }
}
