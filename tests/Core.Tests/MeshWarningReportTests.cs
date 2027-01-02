using SandBox.Core;
using Xunit;

namespace Core.Tests;

// Issue #72: メッシュ化で出た警告は、読み込みの警告と同じ出し先（PersistentWorldGenerator.DrainWarnings）に届く。
public class MeshWarningReportTests
{
    [Fact]
    public void MeshWarnings_ReachDrainWarnings()
    {
        var box = new Box(new Vec3(0.375f, 0, 0.375f), new Vec3(0.625f, 1, 0.625f));
        var reg = new BlockRegistry();
        var id = reg.Register(new BlockDefinition("t:door", false, default, null,
            new BlockShape("door", true, box, Array.Empty<ShapeArm>())));
        var world = new World(reg);
        var chunk = new Chunk(new ChunkPos(0, 0));
        world.AddChunk(chunk);
        chunk.Set(5, 5, 5, id); // 向きの記録を書かない
        var dir = Path.Combine(Path.GetTempPath(), "mesh-warn-" + Guid.NewGuid().ToString("N"));
        var gen = new PersistentWorldGenerator(new WorldSaveService(dir), reg, new EmptyGenerator());

        var mesh = new ChunkMesher().Build(world, chunk.Pos, reg);
        gen.ReportWarnings(mesh.Warnings);

        Assert.Equal(mesh.Warnings, gen.DrainWarnings());
        Assert.NotEmpty(mesh.Warnings);
    }

    private sealed class EmptyGenerator : IWorldGenerator
    {
        public Chunk Generate(ChunkPos pos, long seed) => new(pos);
    }
}
