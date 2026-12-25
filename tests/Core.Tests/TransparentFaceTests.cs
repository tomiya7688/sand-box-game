using SandBox.Core;
using Xunit;

namespace Core.Tests;

public class TransparentFaceTests
{
    private static MeshData Build(params (string Id, int X)[] blocks)
    {
        var reg = new BlockRegistry();
        var ids = new Dictionary<string, ushort>
        {
            ["base:stone"] = reg.Register(new BlockDefinition("base:stone", true, default)),
            ["base:glass"] = reg.Register(new BlockDefinition("base:glass", false, default)),
        };
        var world = new World(reg);
        var chunk = new Chunk(new ChunkPos(0, 0));
        foreach (var (id, x) in blocks) chunk.Set(x, 5, 5, ids[id]);
        world.AddChunk(chunk);
        return new ChunkMesher().Build(world, new ChunkPos(0, 0), reg);
    }

    [Fact]
    public void SingleGlass_EmitsSixFaces()
    {
        Assert.Equal(6 * 4, Build(("base:glass", 5)).Vertices.Count);
    }

    [Fact]
    public void StoneNextToGlass_KeepsFaceTowardGlass()
    {
        // 石 6 面（ガラス側も残る）+ ガラス 5 面（石側は覆われる）
        var mesh = Build(("base:stone", 5), ("base:glass", 6));
        Assert.Equal(11 * 4, mesh.Vertices.Count);
    }

    [Fact]
    public void GlassNextToGlass_DrawsSharedFaceOnce()
    {
        var mesh = Build(("base:glass", 5), ("base:glass", 6));
        Assert.Equal(11 * 4, mesh.Vertices.Count);
    }
}
