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
}
