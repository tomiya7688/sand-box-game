using SandBox.Core;
using Xunit;

namespace Core.Tests;

public class MotionExpiryRemeshTests
{
    [Theory]
    [InlineData(15, 4, 1, 0)]   // To が東端: 東隣
    [InlineData(0, 4, -1, 0)]   // To が西端: 西隣
    [InlineData(4, 15, 0, 1)]   // To が南端: 南隣
    [InlineData(4, 0, 0, -1)]   // To が北端: 北隣
    [InlineData(15, 15, 1, 1)]  // To が角: 斜めの隣
    public void MotionExpiry_MarksBoundaryNeighboursOfFromAndToMeshDirty(int lx, int lz, int dx, int dz)
    {
        var reg = new BlockRegistry();
        var stone = reg.Register(new BlockDefinition("t:stone", true, new Color32(1, 2, 3)));
        var world = new World(reg);
        for (int cx = -1; cx <= 1; cx++)
            for (int cz = -1; cz <= 1; cz++)
                world.AddChunk(new Chunk(new ChunkPos(cx, cz)));
        var engine = new BehaviorEngine(world, new Dictionary<ushort, BehaviorDefinition>(), new ActiveBehaviorSet(), seed: 0);

        var to = new WorldPos(lx, 5, lz);
        var from = new WorldPos(lx, 6, lz);
        engine.Motions.Add(new MotionRecord(from, to, stone, engine.TickCount, 1));
        foreach (var c in Enumerable.Range(-1, 3).SelectMany(x => Enumerable.Range(-1, 3).Select(z => world.GetChunk(new ChunkPos(x, z))!)))
            c.MeshDirty = false;

        engine.Tick();
        engine.Tick();

        Assert.Empty(engine.Motions.Records);
        Assert.True(world.GetChunk(new ChunkPos(0, 0))!.MeshDirty);
        Assert.True(world.GetChunk(new ChunkPos(dx, dz))!.MeshDirty, "boundary neighbour must be MeshDirty after expiry");
    }
}
