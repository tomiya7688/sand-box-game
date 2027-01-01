using SandBox.Core;
using Xunit;

namespace Core.Tests;

/// <summary>既定の平地（SurfaceY=8）の層: y=0〜4 は石、y=5〜7 は土、y=8 は草、y=9 は空気（Issue #63）。</summary>
public class FlatTerrainLayerTests
{
    private static BlockRegistry MakeRegistry(out ushort stone, out ushort dirt, out ushort grass)
    {
        var reg = new BlockRegistry();
        stone = reg.Register(new BlockDefinition("base:stone", true, new Color32(128, 128, 128)));
        dirt = reg.Register(new BlockDefinition("base:dirt", true, new Color32(134, 96, 67)));
        grass = reg.Register(new BlockDefinition("base:grass", true, new Color32(0, 200, 0)));
        return reg;
    }

    [Fact]
    public void DefaultSurface_HasStoneBelow_DirtLayer_GrassOnTop()
    {
        var reg = MakeRegistry(out var stone, out var dirt, out var grass);
        var chunk = new FlatTerrainGenerator(reg, 8, FlatTestNames.Base).Generate(new ChunkPos(0, 0), 1);

        Assert.Equal(stone, chunk.Get(3, 4, 3));
        Assert.Equal(stone, chunk.Get(3, 0, 3));
        Assert.Equal(dirt, chunk.Get(3, 5, 3));
        Assert.Equal(dirt, chunk.Get(3, 6, 3));
        Assert.Equal(dirt, chunk.Get(3, 7, 3));
        Assert.Equal(grass, chunk.Get(3, 8, 3));
        Assert.Equal(0, chunk.Get(3, 9, 3));
    }

    [Fact]
    public void DefaultSurface_DirtLayer_IsPresentAtEveryColumn()
    {
        var reg = MakeRegistry(out var stone, out var dirt, out var grass);
        var chunk = new FlatTerrainGenerator(reg, 8, FlatTestNames.Base).Generate(new ChunkPos(0, 0), 1);

        for (int z = 0; z < Chunk.SizeXZ; z++)
        for (int x = 0; x < Chunk.SizeXZ; x++)
        {
            Assert.Equal(stone, chunk.Get(x, 4, z));
            Assert.Equal(dirt, chunk.Get(x, 5, z));
            Assert.Equal(grass, chunk.Get(x, 8, z));
        }
    }
}
